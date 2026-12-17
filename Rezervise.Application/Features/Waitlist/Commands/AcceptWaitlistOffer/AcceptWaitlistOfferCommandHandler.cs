using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Waitlist.Commands.AcceptWaitlistOffer
{
    public class AcceptWaitlistOfferCommandHandler : IRequestHandler<AcceptWaitlistOfferCommand, Result<Guid>>
    {
        private readonly IRepository<WaitlistOffer> _waitlistOfferRepository;
        private readonly IRepository<WaitlistEntry> _waitlistEntryRepository;
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly ISender? _sender;
        private readonly IDateTimeService _dateTime;

        public AcceptWaitlistOfferCommandHandler(
            IRepository<WaitlistOffer> waitlistOfferRepository,
            IRepository<WaitlistEntry> waitlistEntryRepository,
            IRepository<Appointment> appointmentRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IDateTimeService dateTime, ISender? sender = null)
        {
            _waitlistOfferRepository = waitlistOfferRepository;
            _waitlistEntryRepository = waitlistEntryRepository;
            _appointmentRepository = appointmentRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _dateTime = dateTime;
            _sender = sender;
        }

        public async Task<Result<Guid>> Handle(AcceptWaitlistOfferCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Teklif kontrolü
                var offer = await _waitlistOfferRepository.GetByIdAsync(request.OfferId, cancellationToken);
                if (offer is null)
                    return Result<Guid>.Failure(Error.NotFound("Bekleme listesi teklifi", request.OfferId.ToString()));

                // 2. Müşteri kimliği teklifin kaydından çözülür; gövdeye güvenilmez.
                var entry = await _waitlistEntryRepository.GetByIdAsync(offer.WaitlistEntryId, cancellationToken);
                if (entry is null)
                    return Result<Guid>.Failure(Error.NotFound("Bekleme listesi kaydı", offer.WaitlistEntryId.ToString()));

                if (!CallerAuthorization.CanActAsUser(_currentUser, entry.CustomerId))
                    return Result<Guid>.Failure(Error.Forbidden("Bu teklifi yalnızca kendisine gönderilen müşteri kabul edebilir."));

                // 3. Teklifi kabul et (domain kuralı: yalnız Pending ve süresi
                //    henüz dolmamış teklifler kabul edilir).
                var now = _dateTime.UtcNow;
                if (offer.BusinessId != entry.BusinessId || offer.IsDeleted || entry.IsDeleted)
                    return Result<Guid>.Failure(Error.Forbidden());
                if (offer.Status == EnumWaitlistOfferStatus.Accepted)
                    return Result<Guid>.Success(offer.Id);
                if (_sender is not null)
                {
                    if (offer.Status != EnumWaitlistOfferStatus.Pending || offer.ExpiresAt <= now ||
                        entry.Status != EnumWaitlistEntryStatus.Active)
                        return Result<Guid>.Failure(Error.Conflict("Teklif artık geçerli değil."));
                    var employee = offer.EmployeeId ?? entry.PreferredEmployeeId;
                    var eligible = await _unitOfWork.Repository<EmployeeService>().FindAsync(x =>
                        x.ServiceId == entry.ServiceId && x.IsActive && !x.IsDeleted &&
                        (!employee.HasValue || x.EmployeeId == employee), cancellationToken);
                    var ids = eligible.Select(x => x.EmployeeId).ToArray();
                    var staff = await _unitOfWork.Repository<Employee>().FindAsync(x => x.BusinessId == entry.BusinessId
                        && ids.Contains(x.Id) && !x.IsDeleted && x.IsActive && x.IsAvailableForBooking, cancellationToken);
                    foreach (var candidate in staff.OrderBy(x => x.DisplayOrder))
                    {
                        var result = await _sender.Send(new Appointments.Commands.CreateAppointment.CreateAppointmentCommand
                        {
                            BusinessId = entry.BusinessId, ServiceId = entry.ServiceId, EmployeeId = candidate.Id,
                            AppointmentDate = offer.SlotStart, UserId = entry.CustomerId, RequesterId = entry.CustomerId,
                            WaitlistOfferId = offer.Id
                        }, cancellationToken);
                        if (result.IsSuccess) return Result<Guid>.Success(offer.Id);
                        if (result.Error!.Code != "CONFLICT") return result;
                    }
                    return Result<Guid>.Failure(Error.Conflict("Uygun çalışan bulunamadı."));
                }
                offer.Accept(now);

                // 4. Atomik yeniden kontrol (doküman 10.6): kabul anında slot
                //    hala müsait mi? Aynı slot için aktif randevu varsa Conflict.
                var slotTaken = await _appointmentRepository.FindAsync(
                    a => a.BusinessId == offer.BusinessId &&
                         a.AppointmentDate == offer.SlotStart &&
                         (a.Status == EnumAppointmentStatus.Pending ||
                          a.Status == EnumAppointmentStatus.Confirmed) &&
                         !a.IsDeleted,
                    cancellationToken);

                if (slotTaken.Any())
                    return Result<Guid>.Failure(Error.Conflict("Slot artık müsait değil."));

                // 5. Aynı slot için diğer Pending teklifleri geçersizleştir.
                var otherPendingOffers = await _waitlistOfferRepository.FindAsync(
                    o => o.BusinessId == offer.BusinessId &&
                         o.SlotStart == offer.SlotStart &&
                         o.Status == EnumWaitlistOfferStatus.Pending &&
                         o.Id != offer.Id &&
                         !o.IsDeleted,
                    cancellationToken);

                foreach (var other in otherPendingOffers)
                    other.Supersede();

                // 6. Kabul edilen müşteriye ait kaydı tamamla.
                entry.Fulfill(now);

                await _waitlistOfferRepository.UpdateAsync(offer, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(offer.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Bekleme listesi teklifi kabul edilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
