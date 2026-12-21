using MediatR;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.AppUpdates.Queries.GetAppUpdateCheck
{
    /// <summary>
    /// Public update-check işleyicisi: platform ve sürümü doğrular,
    /// aktif kurala göre aksiyonu ve mesajı hesaplar.
    /// </summary>
    public class GetAppUpdateCheckQueryHandler
        : IRequestHandler<GetAppUpdateCheckQuery, Result<AppUpdateCheckDto>>
    {
        private readonly IRepository<AppUpdatePolicy> _policyRepository;

        public GetAppUpdateCheckQueryHandler(IRepository<AppUpdatePolicy> policyRepository)
        {
            _policyRepository = policyRepository;
        }

        public async Task<Result<AppUpdateCheckDto>> Handle(
            GetAppUpdateCheckQuery request,
            CancellationToken cancellationToken)
        {
            if (!AppUpdateRules.TryNormalizePlatform(request.Platform, out var platform))
            {
                return Result<AppUpdateCheckDto>.Failure(
                    Error.Validation("Geçersiz platform. Değer 'ios' veya 'android' olmalıdır."));
            }

            var currentVersion = request.Version?.Trim() ?? string.Empty;
            if (!AppUpdateRules.IsValidVersion(currentVersion))
            {
                return Result<AppUpdateCheckDto>.Failure(
                    Error.Validation("Sürüm numarası 'x.y.z' biçiminde olmalıdır (örnek: 1.0.0)."));
            }

            try
            {
                var policies = await _policyRepository.FindAsync(
                    p => p.Platform == platform,
                    cancellationToken);
                var policy = policies.FirstOrDefault();

                // Kural yoksa veya pasifse güncelleme istenmez; alanlar boş döner.
                if (policy is null || !policy.IsActive)
                {
                    return Result<AppUpdateCheckDto>.Success(new AppUpdateCheckDto
                    {
                        Action = AppUpdatePolicy.ActionNone,
                        Platform = platform,
                        CurrentVersion = currentVersion,
                        MinVersion = policy?.MinVersion ?? string.Empty,
                        LatestVersion = policy?.LatestVersion ?? string.Empty,
                        StoreUrl = policy?.StoreUrl ?? string.Empty,
                        Message = string.Empty
                    });
                }

                var action = policy.ComputeAction(currentVersion);
                var message = action switch
                {
                    AppUpdatePolicy.ActionForce => policy.ForceMessage,
                    AppUpdatePolicy.ActionOptional => policy.OptionalMessage,
                    _ => string.Empty
                };

                return Result<AppUpdateCheckDto>.Success(new AppUpdateCheckDto
                {
                    Action = action,
                    Platform = policy.Platform,
                    CurrentVersion = currentVersion,
                    MinVersion = policy.MinVersion,
                    LatestVersion = policy.LatestVersion,
                    StoreUrl = policy.StoreUrl,
                    Message = message
                });
            }
            catch (Exception ex)
            {
                return Result<AppUpdateCheckDto>.Failure(
                    Error.Internal("Güncelleme kontrolü sırasında bir hata oluştu.", ex.Message));
            }
        }
    }
}
