using System.Data;
using Rezervise.Application.Common.Abstractions;
using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Common.Errors;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Availability;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Appointments.Commands.CreateAppointment
{
    public class CreateAppointmentCommandHandler : IRequestHandler<CreateAppointmentCommand, Result<Guid>>
    {
        private const string BlacklistMessage = "Randevunuz oluşturulamıyor, lütfen işletme ile iletişime geçiniz.";

        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Service> _serviceRepository;
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<BlacklistEntry> _blacklistRepository;
        private readonly IRepository<IdempotencyRecord> _idempotencyRepository;
        private readonly IRepository<EmployeeSpecialWorkingHour> _specialHourRepository;
        private readonly IAppointmentBookingGuard _bookingGuard;
        private readonly IDateTimeService _dateTimeService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly RezerviseMetrics _metrics;
        private readonly Capacity.BookingCapacity? _capacity;
        private readonly ICurrentUserService _currentUser;

        public CreateAppointmentCommandHandler(
            IRepository<Appointment> appointmentRepository,
            IRepository<Business> businessRepository,
            IRepository<Service> serviceRepository,
            IRepository<Employee> employeeRepository,
            IRepository<User> userRepository,
            IRepository<BlacklistEntry> blacklistRepository,
            IRepository<IdempotencyRecord> idempotencyRepository,
            IRepository<EmployeeSpecialWorkingHour> specialHourRepository,
            IAppointmentBookingGuard bookingGuard,
            IDateTimeService dateTimeService,
            IUnitOfWork unitOfWork,
            RezerviseMetrics metrics,
            ICurrentUserService currentUser,
            Capacity.BookingCapacity? capacity = null)
        {
            _appointmentRepository = appointmentRepository;
            _businessRepository = businessRepository;
            _serviceRepository = serviceRepository;
            _employeeRepository = employeeRepository;
            _userRepository = userRepository;
            _blacklistRepository = blacklistRepository;
            _idempotencyRepository = idempotencyRepository;
            _specialHourRepository = specialHourRepository;
            _bookingGuard = bookingGuard;
            _dateTimeService = dateTimeService;
            _unitOfWork = unitOfWork;
            _metrics = metrics;
            _currentUser = currentUser;
            _capacity = capacity;
        }

        public async Task<Result<Guid>> Handle(CreateAppointmentCommand request, CancellationToken cancellationToken)
        {
            try
            {
                var now = _dateTimeService.UtcNow;
                // ProposalId dışarıdan bağlanamaz. Süreli bağlantıyı veya işletmenin
                // otomatik tekrar ayarını doğrulayan Rebooking servisi üretir.
                RebookProposal? proposal = null;
                if (request.ProposalId is Guid proposalId)
                {
                    proposal = await _unitOfWork.Repository<RebookProposal>().GetByIdAsync(proposalId,cancellationToken);
                    if (proposal == null || proposal.IsDeleted || proposal.ExpiresAt <= now || proposal.BusinessId != request.BusinessId
                        || proposal.CustomerId != request.UserId || proposal.ProposedAt != request.AppointmentDate)
                        return Result<Guid>.Failure(Error.Forbidden());
                    var source = await _appointmentRepository.GetByIdAsync(proposal.AppointmentId,cancellationToken);
                    if (source is null || source.IsDeleted || source.Status != EnumAppointmentStatus.Completed ||
                        source.BusinessId != proposal.BusinessId || source.UserId != proposal.CustomerId ||
                        source.ServiceId != request.ServiceId || source.EmployeeId != request.EmployeeId || source.GroupSize != request.GroupSize)
                        return Result<Guid>.Failure(Error.Forbidden());
                    if (proposal.AcceptedAppointmentId.HasValue) return Result<Guid>.Success(proposal.AcceptedAppointmentId.Value);
                    request.RequesterId = proposal.CustomerId;
                }
                else
                {
                    if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
                        return Result<Guid>.Failure(Error.Unauthorized("Auth.Unauthorized"));
                    request.RequesterId = _currentUser.UserId.Value;
                }

                // Müşteri biçimi: kayıtlı kullanıcı veya misafir ad-soyad.
                // İkisinin birlikte gönderilmesi validator tarafından reddedilir.
                var hasUserId = request.UserId.HasValue && request.UserId.Value != Guid.Empty;
                var customerUserId = hasUserId ? request.UserId!.Value : (Guid?)null;

                // Bütün kontroller ve yazmalar aynı SERIALIZABLE transaction içinde.
                var result = await _unitOfWork.ExecuteInTransactionAsync(async token =>
                {
                    // 0. Idempotency: anahtar isteği yapan kişiyle birlikte scope'lanır.
                    if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
                    {
                        var existingRecords = await _idempotencyRepository.FindAsync(
                            r => r.Key == request.IdempotencyKey && r.UserId == request.RequesterId,
                            token);

                        var existingRecord = existingRecords.FirstOrDefault();
                        if (existingRecord is not null)
                            return Result<Guid>.Success(existingRecord.AppointmentId);
                    }

                    // 1. Requester kontrolü
                    if (await _userRepository.GetByIdAsync(request.RequesterId, token) is null)
                        return Result<Guid>.Failure(Error.NotFound("Kullanıcı", request.RequesterId.ToString()));

                    // 2. İşletme kontrolü
                    var business = await _businessRepository.GetByIdWithIncludesAsync(
                        request.BusinessId,
                        token,
                        b => b.WorkingHours,
                        b => b.SpecialClosures);

                    if (business is null)
                        return Result<Guid>.Failure(Error.NotFound("İşletme", request.BusinessId.ToString()));

                    if (!business.IsActive)
                        return Result<Guid>.Failure(Error.BusinessRule("İşletme aktif değil."));

                    // Backoffice onayı gelmeyen işletme randevu kabul edemez:
                    // kayıt sonrası işletme, insan incelemesi tamamlanana kadar çalışmaz.
                    if (!business.IsApproved)
                        return Result<Guid>.Failure(
                            Error.BusinessRule("İşletme henüz onaylanmadı; randevu kabul edemez."));

                    // 3. Hizmet kontrolü
                    var service = await _serviceRepository.GetByIdAsync(request.ServiceId, token);
                    if (service is null)
                        return Result<Guid>.Failure(Error.NotFound("Hizmet", request.ServiceId.ToString()));

                    if (!service.IsActive)
                        return Result<Guid>.Failure(Error.BusinessRule("Hizmet aktif değil."));

                    if (service.BusinessId != request.BusinessId)
                        return Result<Guid>.Failure(Error.BusinessRule("Hizmet bu işletmeye ait değil."));

                    // 4. Çalışan kontrolü
                    var employee = await _employeeRepository.GetByIdWithIncludesAsync(
                        request.EmployeeId,
                        token,
                        e => e.EmployeeServices,
                        e => e.WorkingHours,
                        e => e.TimeOffs);

                    if (employee is null)
                        return Result<Guid>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                    if (!employee.IsActive)
                        return Result<Guid>.Failure(Error.BusinessRule("Çalışan aktif değil."));

                    if (!employee.IsAvailableForBooking)
                        return Result<Guid>.Failure(Error.BusinessRule("Çalışan su anda randevu kabul etmiyor."));

                    if (employee.BusinessId != request.BusinessId)
                        return Result<Guid>.Failure(Error.BusinessRule("Çalışan bu işletmeye ait değil."));

                    // 5. Çalışan bu hizmeti verebiliyor mü?
                    if (!employee.CanProvideService(request.ServiceId))
                        return Result<Guid>.Failure(Error.BusinessRule("Çalışan bu hizmeti veremiyor."));

                    // 6. Yetki kontrolü - kimlik JWT üzerinden çözülür.
                    var authorizationResult = proposal == null ? await CheckAuthorizationAsync(request, business, token) : Result.Success();
                    if (authorizationResult.IsFailure)
                        return Result<Guid>.Failure(authorizationResult.Error!);

                    // 7. Çalışma saati kontrolü. İstek UTC anıdır; mesai saatleri işletme
                    //    yerel duvar saatinde tutulur. Tüm aralık yerel zamanda kontrol edilir.
                    //    Sıra: işletme kapalı günü → çalışan override → haftalık → işletme.
                    var start = request.AppointmentDate;
                    var durationMinutes = service.DurationInMinutes;
                    var end = start.AddMinutes(durationMinutes);
                    var localStart = _dateTimeService.ToBusinessLocalTime(start);
                    var localEnd = localStart.AddMinutes(durationMinutes);

                    if (business.IsClosedBySpecialClosure(localStart, localEnd))
                        return Result<Guid>.Failure(Error.BusinessRule("İşletme bu tarihte kapalı."));

                    var specialHours = await _specialHourRepository.FindAsync(
                        s => s.EmployeeId == request.EmployeeId &&
                             s.Date == localStart.Date &&
                             !s.IsDeleted,
                        token);

                    var effectiveDay = AvailabilityPolicy.ResolveEffectiveDay(
                        business, employee, specialHours.FirstOrDefault(), localStart.Date);

                    if (effectiveDay is null)
                        return Result<Guid>.Failure(Error.BusinessRule("İşletme veya çalışan bu gün kapalı."));

                    if (!effectiveDay.Covers(localStart, localEnd))
                        return Result<Guid>.Failure(Error.BusinessRule("Çalışan bu saatte çalışmıyor."));

                    if (employee.IsOnApprovedTimeOff(localStart, localEnd))
                        return Result<Guid>.Failure(Error.BusinessRule("Çalışan bu tarihte izinde."));

                    // 8-9. Kullanıcı hesabına bağlı kontroller (kara liste ve
                    //      peş peşe aktif randevu sınırı) yalnızca kayıtlı
                    //      müşteri randevularında uygulanır. Misafir randevuda
                    //      hesap olmadığı için atlanır.
                    var activeAppointmentCount = 0;
                    var activeLimitReached = false;

                    if (customerUserId is Guid customerId)
                    {
                        if (await IsBlacklistedAsync(customerId, request.BusinessId, token))
                            return Result<Guid>.Failure(Error.BusinessRule(BlacklistMessage));

                        activeAppointmentCount = await CountActiveAppointmentsAsync(
                            customerId, request.BusinessId, now, token, request.SeriesId);
                        activeLimitReached = activeAppointmentCount >= 2;
                    }

                    // 10. Çakışma kontrolü: SERIALIZABLE + aralık kilidi ile tek transaction.
                    var hasConflict = await _bookingGuard.HasConflictAsync(
                        request.EmployeeId,
                        start,
                        end,
                        durationMinutes,
                        excludeAppointmentId: null,
                        cancellationToken: token,
                        bufferMinutes: business.AppointmentBufferMinutes);

                    if (hasConflict && (_capacity == null || !await _capacity.CanShare(service, request.EmployeeId, start, end,
                        business.AppointmentBufferMinutes, request.GroupSize, null, customerUserId, token)))
                        return Result<Guid>.Failure(ConcurrencyErrors.BookingConflict());

                    if (customerUserId is Guid confirmedCustomerId)
                    {
                        // 11. Çakışma sonrası kara liste tekrar kontrolü.
                        if (await IsBlacklistedAsync(confirmedCustomerId, request.BusinessId, token))
                            return Result<Guid>.Failure(Error.BusinessRule(BlacklistMessage));

                        // 12. Limit asıldıysa kara listeye yazma ve kullanıcı kilidi
                        //     aynı transaction'da.
                        if (activeLimitReached)
                        {
                            // Sistem tarafından üretilen tekrarlar müşterinin ihlal sayısını artırmaz.
                            if (request.SeriesId.HasValue || request.ProposalId.HasValue)
                                return Result<Guid>.Failure(Error.Conflict("Aktif randevu sınırı dolu."));

                            var blacklistEntry = new BlacklistEntry(
                                confirmedCustomerId,
                                request.BusinessId,
                                activeAppointmentCount + 1,
                                "Peş peşe 3 aktif randevu");

                            await _blacklistRepository.AddAsync(blacklistEntry, token);
                            await CheckAndLockUserIfNeededAsync(confirmedCustomerId, token);

                            return Result<Guid>.Failure(Error.BusinessRule(BlacklistMessage));
                        }
                    }

                    // 13. Randevu + idempotency kaydı
                    var appointment = customerUserId is Guid appointmentCustomerId
                        ? new Appointment(
                            appointmentCustomerId,
                            request.BusinessId,
                            request.ServiceId,
                            request.EmployeeId,
                            start,
                            request.Notes)
                        : new Appointment(
                            request.BusinessId,
                            request.ServiceId,
                            request.EmployeeId,
                            start,
                            request.GuestFirstName!.Trim(),
                            request.GuestLastName!.Trim(),
                            request.GuestPhoneNumber!.Trim(),
                            request.Notes);

                    // Bitiş saati her zaman yazılır; çakışma penceresi DB ile aynı olur.
                    appointment.SetEndTime(end);

                    // Domain tarafındaki geçmiş tarih kontrolü aynı referans zamanı kullanır.
                    appointment.SetAppointmentDate(start, now);

                    var offer = request.WaitlistOfferId.HasValue
                        ? await _unitOfWork.Repository<WaitlistOffer>().GetByIdAsync(request.WaitlistOfferId.Value, token) : null;
                    if (request.WaitlistOfferId.HasValue && (offer is null || offer.BusinessId != appointment.BusinessId ||
                        offer.Status != EnumWaitlistOfferStatus.Pending || offer.ExpiresAt <= now || offer.SlotStart != start))
                        return Result<Guid>.Failure(Error.Conflict("Teklif artık geçerli değil."));
                    if (_capacity is not null)
                    {
                        var error = await _capacity.ReserveAsync(appointment, service, request.GroupSize, request.SeriesId, token);
                        if (error is not null) return Result<Guid>.Failure(error);
                    }
                    else appointment.Snapshot(service.PriceAmount, service.PriceCurrency, 1, null, null);
                    if (request.WalkInId is Guid walkInId)
                    {
                        var waiting = await _unitOfWork.Repository<WalkInEntry>().GetByIdAsync(walkInId,token);
                        if (waiting == null || waiting.IsDeleted || waiting.BusinessId != request.BusinessId || waiting.ServiceId != request.ServiceId ||
                            waiting.Status is not ("Called" or "Waiting")) return Result<Guid>.Failure(Error.Conflict("Sıra kaydı artık uygun değil."));
                        if (waiting.Status == "Waiting") waiting.Advance("call",now);
                        waiting.Advance("complete",now);
                    }
                    if (offer is not null)
                    {
                        var entry = await _unitOfWork.Repository<WaitlistEntry>().GetByIdAsync(offer.WaitlistEntryId, token);
                        if (entry is null || entry.CustomerId != customerUserId || entry.ServiceId != appointment.ServiceId ||
                            entry.BusinessId != appointment.BusinessId || entry.Status != EnumWaitlistEntryStatus.Active)
                            throw new DomainException("Bekleme listesi kaydı geçersiz.");
                        offer.Accept(now);
                        offer.AcceptedAppointmentId = appointment.Id;
                        entry.Fulfill(now);
                        var others = await _unitOfWork.Repository<WaitlistOffer>().FindAsync(o =>
                            o.BusinessId == offer.BusinessId && o.Id != offer.Id && o.Status == EnumWaitlistOfferStatus.Pending
                            && (o.SlotStart == start || o.WaitlistEntryId == entry.Id), token);
                        foreach (var other in others) other.Supersede();
                    }
                    if (proposal != null) proposal.AcceptedAppointmentId = appointment.Id;
                    await _appointmentRepository.AddAsync(appointment, token);

                    if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
                    {
                        var record = new IdempotencyRecord(
                            request.IdempotencyKey, request.RequesterId, appointment.Id, now);

                        await _idempotencyRepository.AddAsync(record, token);
                    }

                    return Result<Guid>.Success(appointment.Id);
                }, IsolationLevel.Serializable, cancellationToken);

                // Ölçüm yalnızca gerçekten yeni randevu oluşursa artar.
                if (result.IsSuccess)
                    _metrics.RecordAppointmentCreated();

                return result;
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception)
            {
                return Result<Guid>.Failure(Error.Internal("Randevu oluşturulurken bir hata oluştu."));
            }
        }

        // ===== YETKI KONTROLU =====
        private async Task<Result> CheckAuthorizationAsync(
            CreateAppointmentCommand request,
            Business business,
            CancellationToken cancellationToken)
        {
            var hasUserId = request.UserId.HasValue && request.UserId.Value != Guid.Empty;

            // KURAL 1: Kayıtlı müşteri kendisi için randevu oluşturuyor veya yönetici.
            if (hasUserId && CallerAuthorization.CanActAsUser(_currentUser, request.UserId!.Value))
                return Result.Success();

            // KURAL 2: İşletme sahibi kendi işletmesinde randevu oluşturuyor.
            if (CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                return Result.Success();

            // KURAL 3: İşletmenin aktif çalışanı yalnızca kendi işletmesinde
            //          randevu oluşturabilir. Başka işletmede yetki yoktur.
            var callerEmployee = await EmployeeAuthorizationHelper.FindCallerEmployeeAsync(
                _employeeRepository, request.RequesterId, request.BusinessId, cancellationToken);

            if (callerEmployee is not null && callerEmployee.IsActive)
                return Result.Success();

            // KURAL 4: Başka birine/işletmeye randevu oluşturma yetkisi yok.
            return Result.Failure(
                Error.Forbidden("Yalnızca kendi işletmenizde randevu oluşturabilirsiniz."));
        }

        // ===== KARA LISTE KONTROLU =====
        private async Task<bool> IsBlacklistedAsync(
            Guid userId,
            Guid businessId,
            CancellationToken cancellationToken)
        {
            return await _blacklistRepository.ExistsAsync(
                b => b.UserId == userId &&
                     b.BusinessId == businessId && b.RemovedAt == null &&
                     !b.IsDeleted,
                cancellationToken);
        }

        // ===== 3. AKTIF RANDEVU KONTROLU =====
        private async Task<int> CountActiveAppointmentsAsync(
            Guid userId,
            Guid businessId,
            DateTime now,
            CancellationToken cancellationToken, Guid? seriesId)
        {
            // Aktif = tarihi gelmemiş, iptal edilmemiş, tamamlanmamış
            var appointments = await _appointmentRepository.FindAsync(
                a => a.UserId == userId &&
                     a.BusinessId == businessId &&
                     a.Status != EnumAppointmentStatus.Cancelled &&
                     a.Status != EnumAppointmentStatus.Completed &&
                     a.AppointmentDate > now &&
                     !a.IsDeleted,
                cancellationToken);

            return appointments.Where(a => seriesId == null || a.SeriesId != seriesId)
                .Select(a => a.SeriesId ?? a.Id).Distinct().Count();
        }

        // ===== 3 FARKLI ISLETMEDE KARA LISTEDE MI? =====
        private async Task CheckAndLockUserIfNeededAsync(
            Guid userId,
            CancellationToken cancellationToken)
        {
            // Bu kullanıcının kara listede öldüğü farklı işletme sayısı
            var blacklistEntries = await _blacklistRepository.FindAsync(
                b => b.UserId == userId && !b.IsDeleted,
                cancellationToken);

            var distinctBusinessCount = blacklistEntries
                .Select(b => b.BusinessId)
                .Distinct()
                .Count();

            if (distinctBusinessCount >= 3)
            {
                var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
                if (user is not null && user.AccountStatus != EnumAccountStatus.Locked)
                {
                    user.LockAccount("3 farklı işletmede kara listeye girildi", "System");
                }
            }
        }
    }
}
