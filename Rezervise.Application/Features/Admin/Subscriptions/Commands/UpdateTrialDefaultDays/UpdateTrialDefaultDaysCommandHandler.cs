using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetSubscriptionSettings;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Commands.UpdateTrialDefaultDays
{
    /// <summary>
    /// Yeni aboneliklerde kullanılacak varsayılan trial gün sayısını
    /// günceller. Değişiklik denetim kaydı üretir.
    /// </summary>
    public class UpdateTrialDefaultDaysCommand
        : IRequest<Result<SubscriptionSettingsDto>>
    {
        public int Days { get; set; }
        public string? Reason { get; set; }
    }

    public class UpdateTrialDefaultDaysCommandHandler
        : IRequestHandler<UpdateTrialDefaultDaysCommand, Result<SubscriptionSettingsDto>>
    {
        /// <summary>Ayar anahtarı; fiyat servisiyle aynı olmalı.</summary>
        public const string SettingKey = "Subscription.DefaultTrialDays";

        private readonly IRepository<SystemSetting> _settingRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;

        public UpdateTrialDefaultDaysCommandHandler(
            IRepository<SystemSetting> settingRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext)
        {
            _settingRepository = settingRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
        }

        public async Task<Result<SubscriptionSettingsDto>> Handle(
            UpdateTrialDefaultDaysCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                if (request.Days <= 0 || request.Days > 365)
                    return Result<SubscriptionSettingsDto>.Failure(
                        Error.Validation("Varsayılan trial gün sayısı 1-365 arasında olmalıdır."));

                var settings = await _settingRepository.FindAsync(
                    s => s.Key == SettingKey && !s.IsDeleted, cancellationToken);

                var setting = settings.FirstOrDefault();

                if (setting is null)
                {
                    setting = new SystemSetting(
                        SettingKey,
                        request.Days.ToString(),
                        "Yeni aboneliklerde varsayılan deneme süresi (gün).");

                    await _settingRepository.AddAsync(setting, cancellationToken);
                }
                else
                {
                    var oldValue = setting.Value;
                    setting.SetValue(request.Days.ToString());
                    await _settingRepository.UpdateAsync(setting, cancellationToken);

                    await AdminAuditRecorder.RecordAsync(
                        _auditSink,
                        _auditContext,
                        _currentUser.UserId,
                        null,
                        "SystemSetting",
                        setting.Id.ToString(),
                        "Update",
                        $"Value={oldValue}",
                        $"Value={setting.Value}",
                        request.Reason,
                        cancellationToken);
                }

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<SubscriptionSettingsDto>.Success(
                    new SubscriptionSettingsDto { DefaultTrialDays = request.Days });
            }
            catch (DomainException ex)
            {
                return Result<SubscriptionSettingsDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<SubscriptionSettingsDto>.Failure(
                    Error.Internal("Trial ayarı güncellenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
