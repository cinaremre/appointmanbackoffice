using System.Text.Json;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Businesses.Commands.ApproveBusinessClosureByAdmin
{
    /// <summary>
    /// İşletme kapatma talebi onay handler'i. Onay, Business.ApproveClosure
    /// metoduyla entity üzerinde yapılır; işletme kapanır, "ApproveClosure"
    /// aksiyonu denetim kaydına yazılır ve sahibine bilgilendirme bildirimi
    /// oluşturulur.
    /// </summary>
    public class ApproveBusinessClosureByAdminCommandHandler
        : IRequestHandler<ApproveBusinessClosureByAdminCommand, Result<Guid>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Notification> _notificationRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public ApproveBusinessClosureByAdminCommandHandler(
            IRepository<Business> businessRepository,
            IRepository<Notification> notificationRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _businessRepository = businessRepository;
            _notificationRepository = notificationRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<Guid>> Handle(ApproveBusinessClosureByAdminCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Yönetici kimliği denetim kaydı için zorunludur.
                if (_currentUser.UserId is null)
                    return Result<Guid>.Failure(Error.Unauthorized());

                // 2. İşletme kontrolü.
                var business = await _businessRepository.GetByIdAsync(request.BusinessId, cancellationToken);

                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", request.BusinessId.ToString()));

                // 3. Bekleyen kapatma talebi yoksa onaylanacak bir işlem yoktur.
                if (!business.IsClosureRequested)
                    return Result<Guid>.Failure(Error.Conflict("Bekleyen kapatma talebi yok."));

                // 4. Önceki durum denetim kaydı için yakalanır.
                var oldValues = JsonSerializer.Serialize(new
                {
                    Status = business.IsActive ? "Active" : "Suspended",
                    IsClosureRequested = true
                });

                // 5. Entity'nin kendi kapatma akışı kullanılır: talep temizlenir,
                //    işletme kapatılır ve ClosedAt işaretlenir.
                var reason = string.IsNullOrWhiteSpace(request.Reason)
                    ? business.ClosureRequestReason
                    : request.Reason;

                business.ApproveClosure(_currentUser.UserId.Value.ToString(), reason);

                // 6. Sahibine bilgilendirme bildirimi.
                var notification = new Notification(
                    business.OwnerId,
                    "İşletmeniz Kapatıldı",
                    string.IsNullOrWhiteSpace(reason)
                        ? "Kapatma talebiniz onaylandı; işletmeniz kapatılmıştır."
                        : $"Kapatma talebiniz onaylandı; işletmeniz kapatılmıştır. Gerekçe: {reason}",
                    EnumNotificationType.System,
                    $"/businesses/{business.Id}");

                await _notificationRepository.AddAsync(notification, cancellationToken);

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // 7. Denetim kaydı: Action=ApproveClosure.
                await _auditSink.RecordAsync(
                    _currentUser.UserId.Value,
                    ResolveActorRole(),
                    business.Id,
                    "Business",
                    business.Id.ToString(),
                    "ApproveClosure",
                    oldValues,
                    JsonSerializer.Serialize(new { Status = "Closed", IsActive = false }),
                    string.IsNullOrWhiteSpace(request.Reason) ? "Kapatma talebi onaylandı" : request.Reason,
                    _auditContext.CorrelationId,
                    _auditContext.IpAddress,
                    cancellationToken);

                return Result<Guid>.Success(business.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(
                    Error.Internal("Kapatma talebi onaylanırken bir hata oluştu.", ex.Message));
            }
        }

        /// <summary>
        /// Denetim kaydına yazılacak rol: bilinen ilk rol; roller çözülemiyorsa
        /// geriye dönük uyumluluk için "Admin" sabiti.
        /// </summary>
        private string ResolveActorRole()
            => _currentUser.Roles.FirstOrDefault() ?? "Admin";
    }
}
