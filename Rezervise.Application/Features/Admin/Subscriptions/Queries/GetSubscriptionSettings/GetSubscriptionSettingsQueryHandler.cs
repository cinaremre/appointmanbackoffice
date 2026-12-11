using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Queries.GetSubscriptionSettings
{
    /// <summary>
    /// Abonelik sistem ayarları. Şu an tek ayar varsayılan trial gün
    /// sayısıdır; değer <see cref="ISubscriptionPricingService"/> ile aynı
    /// anahtardan okunur.
    /// </summary>
    public class GetSubscriptionSettingsQuery
        : IRequest<Result<SubscriptionSettingsDto>>
    {
    }

    public class SubscriptionSettingsDto
    {
        public int DefaultTrialDays { get; set; }
    }

    public class GetSubscriptionSettingsQueryHandler
        : IRequestHandler<GetSubscriptionSettingsQuery, Result<SubscriptionSettingsDto>>
    {
        private readonly ISubscriptionPricingService _pricing;

        public GetSubscriptionSettingsQueryHandler(ISubscriptionPricingService pricing)
        {
            _pricing = pricing;
        }

        public async Task<Result<SubscriptionSettingsDto>> Handle(
            GetSubscriptionSettingsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var days = await _pricing.GetDefaultTrialDaysAsync(cancellationToken);

                return Result<SubscriptionSettingsDto>.Success(
                    new SubscriptionSettingsDto { DefaultTrialDays = days });
            }
            catch (Exception ex)
            {
                return Result<SubscriptionSettingsDto>.Failure(
                    Error.Internal("Abonelik ayarları getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
