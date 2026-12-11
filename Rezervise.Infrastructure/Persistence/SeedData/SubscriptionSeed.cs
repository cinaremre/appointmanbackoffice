using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// Abonelik modülünün demo/test başlangıç verisi: sistem ayarı, iki örnek
    /// paket ve fiyat satırı olmayan mevcut planlar için geriye dönük fiyat.
    /// Mevcut kayıt varsa dokunulmaz (idempotent).
    /// </summary>
    public static class SubscriptionSeed
    {
        /// <summary>Geriye dönük fiyat üretiminde kullanılan KDV oranı.</summary>
        private const decimal DefaultVatRate = 20m;

        public static async Task SeedAsync(
            Rezervise.Infrastructure.Persistence.Context.AppDbContext context,
            ILogger logger)
        {
            if (!await context.SystemSettings.AnyAsync(s => s.Key == SubscriptionPricingService.DefaultTrialDaysKey))
            {
                context.SystemSettings.Add(new SystemSetting(
                    SubscriptionPricingService.DefaultTrialDaysKey,
                    SubscriptionPricingService.FallbackTrialDays.ToString(),
                    "Yeni aboneliklerde varsayılan deneme süresi (gün)."));
            }

            var now = DateTime.UtcNow;

            if (!await context.SubscriptionPlans.AnyAsync())
            {
                var starter = new SubscriptionPlan("Başlangıç", 499m, "TRY", EnumBillingPeriod.Monthly);
                var corporate = new SubscriptionPlan("Kurumsal", 4990m, "TRY", EnumBillingPeriod.Yearly);

                context.SubscriptionPlans.AddRange(starter, corporate);

                context.SubscriptionPlanPrices.AddRange(
                    new SubscriptionPlanPrice(
                        starter.Id,
                        EnumBillingPeriod.Monthly,
                        netAmount: 499m,
                        vatRate: DefaultVatRate,
                        validFrom: now.AddDays(-1)),
                    new SubscriptionPlanPrice(
                        corporate.Id,
                        EnumBillingPeriod.Yearly,
                        netAmount: 4990m,
                        vatRate: DefaultVatRate,
                        validFrom: now.AddDays(-1)));
            }
            else
            {
                // Eski sürümden gelen planların fiyat satırı yoksa geçerli
                // fiyatı Plan.Price alanından türetilir; satın alma akışı
                // fiyat satırı olmadan çalışmaz.
                var plans = await context.SubscriptionPlans
                    .Where(p => !p.IsDeleted)
                    .ToListAsync();

                var pricedPlanIds = await context.SubscriptionPlanPrices
                    .Where(p => !p.IsDeleted)
                    .Select(p => p.PlanId)
                    .Distinct()
                    .ToListAsync();

                var pricedSet = pricedPlanIds.ToHashSet();

                foreach (var plan in plans.Where(p => !pricedSet.Contains(p.Id)))
                {
                    if (plan.Price <= 0)
                        continue;

                    context.SubscriptionPlanPrices.Add(new SubscriptionPlanPrice(
                        plan.Id,
                        plan.BillingPeriod,
                        netAmount: plan.Price,
                        vatRate: DefaultVatRate,
                        validFrom: now.AddDays(-1),
                        currency: string.IsNullOrWhiteSpace(plan.Currency) ? "TRY" : plan.Currency));
                }
            }

            await context.SaveChangesAsync();
            logger.LogInformation("Abonelik başlangıç verisi hazır.");
        }
    }
}
