using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// Abonelik modülünün demo/test başlangıç verisi: sistem ayarı, iki örnek
    /// paket, aylık/yıllık fiyat satırları ve seed ile gelen tüm işletmeler
    /// için 1 yıllık paket tanımı. Mevcut kayıt varsa dokunulmaz (idempotent).
    /// </summary>
    public static class SubscriptionSeed
    {
        /// <summary>Demo "Başlangıç" paketinin sabit kimliği.</summary>
        public static readonly Guid StarterPlanId = Guid.Parse("bbb37aa1-f897-433e-b340-c22fb4defe3d");

        /// <summary>Demo "Kurumsal" paketinin sabit kimliği.</summary>
        public static readonly Guid CorporatePlanId = Guid.Parse("c31f8b38-8cbd-406c-a1ef-f29943648c50");

        /// <summary>Geriye dönük fiyat üretiminde kullanılan KDV oranı.</summary>
        private const decimal DefaultVatRate = 20m;

        /// <summary>Seed işletmelerine tanımlanan paket süresi (yıl).</summary>
        private const int BusinessSubscriptionYears = 1;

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
                // Paketler personel sayısına göre tanımlanır; her paket için
                // aylık ve yıllık fiyat satırı ayrı tutulur.
                var starter = new SubscriptionPlan(
                    StarterPlanId, "Başlangıç", 499m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 3);
                var corporate = new SubscriptionPlan(
                    CorporatePlanId, "Kurumsal", 1499m, "TRY", EnumBillingPeriod.Monthly, maxEmployeeCount: 20);

                context.SubscriptionPlans.AddRange(starter, corporate);

                context.SubscriptionPlanPrices.AddRange(
                    new SubscriptionPlanPrice(
                        starter.Id,
                        EnumBillingPeriod.Monthly,
                        netAmount: 499m,
                        vatRate: DefaultVatRate,
                        validFrom: now.AddDays(-1)),
                    new SubscriptionPlanPrice(
                        starter.Id,
                        EnumBillingPeriod.Yearly,
                        netAmount: 4990m,
                        vatRate: DefaultVatRate,
                        validFrom: now.AddDays(-1)),
                    new SubscriptionPlanPrice(
                        corporate.Id,
                        EnumBillingPeriod.Monthly,
                        netAmount: 1499m,
                        vatRate: DefaultVatRate,
                        validFrom: now.AddDays(-1)),
                    new SubscriptionPlanPrice(
                        corporate.Id,
                        EnumBillingPeriod.Yearly,
                        netAmount: 14990m,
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

            // Seed ile sisteme ilk yüklenen işletmelere 1 yıllık paket tanımı.
            await SeedBusinessSubscriptionsAsync(context, logger, now);

            // P0-1: özellik tanımları, plan matrisi, add-on fiyatları ve
            // mevcut işletmeler için 12 aylık geriye dönük uyum override'ları.
            await FeatureSeed.SeedAsync(context, logger);
        }

        /// <summary>
        /// Aboneliği olmayan tüm işletmelere 1 yıllık paket tanımlar. Seed
        /// işletmeleri genellikle birkaç personele sahip olduğundan kapasitesi
        /// en yüksek aktif paket seçilir. Var olan abonelikler korunur.
        /// </summary>
        private static async Task SeedBusinessSubscriptionsAsync(
            Rezervise.Infrastructure.Persistence.Context.AppDbContext context,
            ILogger logger,
            DateTime now)
        {
            // Yalnızca seed ile yüklenen demo işletmeleri kapsanır; uygulama
            // üzerinden sonradan oluşturulan işletmelere dokunulmaz.
            var allBusinessIds = await context.Businesses
                .Where(b => !b.IsDeleted)
                .Select(b => b.Id)
                .ToListAsync();

            var businessIds = allBusinessIds
                .Where(BusinessSeed.SeedBusinessIds.Contains)
                .ToList();

            if (businessIds.Count == 0)
                return;

            var subscribedBusinessIds = await context.BusinessSubscriptions
                .Where(s => !s.IsDeleted)
                .Select(s => s.BusinessId)
                .Distinct()
                .ToListAsync();

            var subscribedSet = subscribedBusinessIds.ToHashSet();
            var pendingBusinessIds = businessIds
                .Where(id => !subscribedSet.Contains(id))
                .ToList();

            if (pendingBusinessIds.Count == 0)
            {
                logger.LogInformation("Tüm işletmelerin aboneliği mevcut, abonelik seed'i atlanıyor.");
                return;
            }

            var plan = await context.SubscriptionPlans
                .Where(p => p.IsActive && !p.IsDeleted)
                .OrderByDescending(p => p.MaxEmployeeCount)
                .FirstOrDefaultAsync();

            if (plan is null)
            {
                logger.LogWarning(
                    "Aktif abonelik paketi bulunamadı; işletme abonelik seed'i atlandı.");
                return;
            }

            var yearlyPrice = await context.SubscriptionPlanPrices
                .Where(p => p.PlanId == plan.Id
                    && p.BillingPeriod == EnumBillingPeriod.Yearly
                    && p.IsActive
                    && !p.IsDeleted
                    && p.ValidFrom <= now
                    && (p.ValidTo == null || now < p.ValidTo))
                .OrderByDescending(p => p.ValidFrom)
                .FirstOrDefaultAsync();

            if (yearlyPrice is null)
            {
                logger.LogWarning(
                    "'{Plan}' paketi için geçerli yıllık fiyat yok; abonelikler fiyat kilidi olmadan oluşturuluyor.",
                    plan.Name);
            }

            var periodEnd = now.AddYears(BusinessSubscriptionYears);

            foreach (var businessId in pendingBusinessIds)
            {
                var subscription = new BusinessSubscription(
                    businessId,
                    plan.Id,
                    now,
                    periodEnd,
                    EnumBillingPeriod.Yearly);

                subscription.Activate(now, periodEnd);

                if (yearlyPrice is not null)
                {
                    subscription.LockPrice(
                        yearlyPrice.Id,
                        yearlyPrice.NetAmount,
                        yearlyPrice.VatRate,
                        yearlyPrice.GrossAmount,
                        yearlyPrice.Currency,
                        now,
                        periodEnd);
                }

                await context.BusinessSubscriptions.AddAsync(subscription);
            }

            await context.SaveChangesAsync();

            logger.LogInformation(
                "{Count} işletmeye 1 yıllık '{Plan}' paketi tanımlandı.",
                pendingBusinessIds.Count,
                plan.Name);
        }
    }
}
