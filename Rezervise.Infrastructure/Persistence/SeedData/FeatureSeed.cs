using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// P0-1 entitlement seed'i: tüm özellik tanımları, plan matrisi, add-on
    /// fiyatları ve mevcut işletmeler için 12 aylık geriye dönük uyum override'ları.
    /// Tüm adımlar idempotenttir; mevcut admin düzenlemelerini ezmez.
    /// </summary>
    public static class FeatureSeed
    {
        public const string LegacyReason = "Legacy grandfathered";
        private const decimal DefaultVatRate = 20m;
        private const int LegacyMonths = 12;
        private static readonly Guid FallbackAdminId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        private sealed record FeatureSeedItem(
            string Code,
            string Name,
            string Description,
            FeatureKind Kind,
            FeatureUnit Unit,
            bool IsConfigurable,
            int? DefaultQuota,
            int SortOrder,
            string GroupName,
            decimal? MonthlyNetPrice);

        private static readonly FeatureSeedItem[] Items =
        {
            new(FeatureCodes.AppointmentBasic, "Randevu Yönetimi",
                "Randevu oluşturma, iptal, erteleme, uygunluk, çakışma ve idempotency.",
                FeatureKind.Core, FeatureUnit.None, false, null, 10, "Randevu", null),
            new(FeatureCodes.CalendarBasic, "Takvim ve Çalışma Saatleri",
                "Çalışma saatleri, izin, özel kapanış ve mola yönetimi.",
                FeatureKind.Core, FeatureUnit.None, false, null, 20, "Randevu", null),
            new(FeatureCodes.StaffServiceBasic, "Personel ve Hizmetler",
                "Personel, hizmet ve personel-hizmet eşlemesi.",
                FeatureKind.Core, FeatureUnit.None, false, null, 30, "Operasyon", null),
            new(FeatureCodes.GuestCustomerBasic, "Misafir Müşteri",
                "Telefon zorunlu misafir müşteri ile randevu.",
                FeatureKind.Core, FeatureUnit.None, false, null, 40, "Randevu", null),
            new(FeatureCodes.NotificationBasic, "Temel Hatırlatma",
                "E-posta ve push ile 24 saat öncesi hatırlatma.",
                FeatureKind.Core, FeatureUnit.None, false, null, 50, "İletişim", null),
            new(FeatureCodes.ConfirmationBasic, "Randevu Teyidi",
                "Push veya e-posta ile teyit isteme.",
                FeatureKind.Core, FeatureUnit.None, false, null, 60, "İletişim", null),
            new(FeatureCodes.DashboardBasic, "Temel Panel",
                "Günlük randevu, no-show ve doluluk özeti.",
                FeatureKind.Core, FeatureUnit.None, false, null, 70, "Analitik", null),
            new(FeatureCodes.BlacklistBasic, "Kara Liste",
                "İşletmenin kendi müşterisini engellemesi.",
                FeatureKind.Core, FeatureUnit.None, false, null, 80, "Operasyon", null),
            new(FeatureCodes.ReviewBasic, "Yorumlar",
                "Yorum toplama ve listeleme.",
                FeatureKind.Core, FeatureUnit.None, false, null, 90, "Operasyon", null),
            new(FeatureCodes.NoShowRiskBasic, "No-show Riski",
                "Risk skoru ve politika bilgilendirmesi (tahsilatsız).",
                FeatureKind.Core, FeatureUnit.None, false, null, 100, "Operasyon", null),

            new(FeatureCodes.SmsReminder, "SMS Hatırlatma",
                "SMS ile randevu hatırlatma ve teyit. Aylık 500 SMS dahildir.",
                FeatureKind.AddOn, FeatureUnit.Message, true, 500, 110, "İletişim", 299m),
            new(FeatureCodes.WhatsAppReminder, "WhatsApp Hatırlatma",
                "WhatsApp Cloud API ile şablon mesaj. Aylık 1.000 mesaj dahildir.",
                FeatureKind.AddOn, FeatureUnit.Message, true, 1000, 120, "İletişim", 499m),
            new(FeatureCodes.WaitlistAutomation, "Bekleme Listesi Otomasyonu",
                "Otomatik boşluk teklifi ve TTL yönetimi.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 130, "Operasyon", 199m),
            new(FeatureCodes.ReengagementAutomation, "Müşteri Geri Kazanımı",
                "Otomatik geri kazanım kampanyaları. Aylık 1.000 mesaj dahildir.",
                FeatureKind.AddOn, FeatureUnit.Message, true, 1000, 140, "İletişim", 249m),
            new(FeatureCodes.AdvancedReporting, "Gelişmiş Raporlama",
                "Trend, ısı haritası ve RevPASH raporları.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 150, "Analitik", 299m),
            new(FeatureCodes.DynamicPricing, "Dinamik Fiyatlandırma",
                "Son dakika boş kapasite için dinamik indirim.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 160, "Randevu", 249m),
            new(FeatureCodes.RecurringAppointments, "Tekrarlayan Randevular",
                "Seri randevu ve otomatik yeniden planlama.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 170, "Randevu", 149m),
            new(FeatureCodes.ResourceCapacity, "Kaynak ve Kapasite",
                "Oda, koltuk ve ekipman kapasite yönetimi.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 180, "Operasyon", 299m),
            new(FeatureCodes.GroupBookings, "Grup Randevuları",
                "Çok kişilik grup randevusu oluşturma.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 190, "Randevu", 199m),
            new(FeatureCodes.WalkInQueue, "Anlık Kuyruk",
                "Randevusuz anlık müşteri kuyruğu.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 200, "Operasyon", 149m),
            new(FeatureCodes.ReviewReply, "Yorum Yanıtlama",
                "İşletmenin müşteri yorumlarına yanıt vermesi.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 210, "Operasyon", 99m),
            new(FeatureCodes.MarketingAttribution, "Pazarlama Atıfı",
                "Kanal bazında pazarlama ROI takibi.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 220, "Analitik", 199m),
            new(FeatureCodes.ServicePackages, "Seans Paketleri",
                "Çok seanslı hizmet paketi tanımı ve satışı.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 230, "Finans", 149m),
            new(FeatureCodes.StockManagement, "Stok Yönetimi",
                "Ürün stok takibi ve stok hareketleri.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 240, "Finans", 149m),
            new(FeatureCodes.CashManagement, "Kasa Yönetimi",
                "İşletmenin kendi kasa ve satış takibi.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 250, "Finans", 149m),
            new(FeatureCodes.CommissionManagement, "Komisyon Yönetimi",
                "Personel komisyon kuralları ve hak edişleri.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 260, "Finans", 149m),
            new(FeatureCodes.DataImport, "Veri İçe Aktarma",
                "Müşteri, hizmet ve randevu verisi içe aktarma.",
                FeatureKind.AddOn, FeatureUnit.None, true, null, 270, "Operasyon", 99m)
        };

        public static async Task SeedAsync(AppDbContext context, ILogger logger)
        {
            var now = DateTime.UtcNow;

            var definitions = await EnsureDefinitionsAsync(context);
            await EnsurePricesAsync(context, definitions, now);
            await EnsurePlanFeaturesAsync(context, definitions);
            await EnsureLegacyOverridesAsync(context, definitions, now);

            await context.SaveChangesAsync();

            logger.LogInformation(
                "Feature seed tamamlandı: {DefinitionCount} tanım, {PriceCount} fiyat.",
                definitions.Count,
                await context.FeaturePrices.CountAsync());
        }

        private static async Task<Dictionary<string, FeatureDefinition>> EnsureDefinitionsAsync(AppDbContext context)
        {
            var existing = await context.FeatureDefinitions
                .Where(d => !d.IsDeleted)
                .ToListAsync();

            var byCode = existing.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);

            foreach (var item in Items)
            {
                if (byCode.ContainsKey(item.Code))
                    continue;

                var definition = new FeatureDefinition(
                    item.Code,
                    item.Name,
                    item.Description,
                    item.Kind,
                    item.Unit,
                    item.IsConfigurable,
                    item.DefaultQuota,
                    item.SortOrder,
                    icon: null,
                    groupName: item.GroupName);

                context.FeatureDefinitions.Add(definition);
                byCode[item.Code] = definition;
            }

            if (context.ChangeTracker.HasChanges())
                await context.SaveChangesAsync();

            return byCode;
        }

        private static async Task EnsurePricesAsync(
            AppDbContext context,
            Dictionary<string, FeatureDefinition> definitions,
            DateTime now)
        {
            foreach (var item in Items.Where(i => i.MonthlyNetPrice.HasValue))
            {
                if (!definitions.TryGetValue(item.Code, out var definition))
                    continue;

                var existingPeriods = await context.FeaturePrices
                    .Where(p => p.FeatureId == definition.Id && !p.IsDeleted)
                    .Select(p => p.BillingPeriod)
                    .ToListAsync();

                var existingSet = existingPeriods.ToHashSet();
                var validFrom = now.AddDays(-1);

                if (!existingSet.Contains(EnumBillingPeriod.Monthly))
                {
                    context.FeaturePrices.Add(new FeaturePrice(
                        definition.Id,
                        EnumBillingPeriod.Monthly,
                        item.MonthlyNetPrice!.Value,
                        DefaultVatRate,
                        validFrom));
                }

                if (!existingSet.Contains(EnumBillingPeriod.Yearly))
                {
                    context.FeaturePrices.Add(new FeaturePrice(
                        definition.Id,
                        EnumBillingPeriod.Yearly,
                        item.MonthlyNetPrice!.Value * 10m,
                        DefaultVatRate,
                        validFrom));
                }
            }
        }

        private static async Task EnsurePlanFeaturesAsync(
            AppDbContext context,
            Dictionary<string, FeatureDefinition> definitions)
        {
            var starter = await context.SubscriptionPlans
                .FirstOrDefaultAsync(p => p.Id == SubscriptionSeed.StarterPlanId && !p.IsDeleted);
            starter ??= await context.SubscriptionPlans
                .FirstOrDefaultAsync(p => p.Name == "Başlangıç" && !p.IsDeleted);

            var corporate = await context.SubscriptionPlans
                .FirstOrDefaultAsync(p => p.Id == SubscriptionSeed.CorporatePlanId && !p.IsDeleted);
            corporate ??= await context.SubscriptionPlans
                .FirstOrDefaultAsync(p => p.Name == "Kurumsal" && !p.IsDeleted);

            var coreCodes = Items.Where(i => i.Kind == FeatureKind.Core).Select(i => i.Code).ToList();

            if (starter is not null)
            {
                foreach (var code in coreCodes)
                {
                    await EnsurePlanFeatureAsync(context, starter.Id, definitions[code], includedQuota: null);
                }
            }

            if (corporate is not null)
            {
                foreach (var code in coreCodes)
                {
                    await EnsurePlanFeatureAsync(context, corporate.Id, definitions[code], includedQuota: null);
                }

                await EnsurePlanFeatureAsync(
                    context, corporate.Id, definitions[FeatureCodes.AdvancedReporting], includedQuota: null);
                await EnsurePlanFeatureAsync(
                    context, corporate.Id, definitions[FeatureCodes.WaitlistAutomation], includedQuota: null);
                await EnsurePlanFeatureAsync(
                    context, corporate.Id, definitions[FeatureCodes.SmsReminder], includedQuota: 500);
            }
        }

        private static async Task EnsurePlanFeatureAsync(
            AppDbContext context,
            Guid planId,
            FeatureDefinition definition,
            int? includedQuota)
        {
            var exists = await context.PlanFeatures.AnyAsync(
                p => p.PlanId == planId && p.FeatureId == definition.Id && !p.IsDeleted);

            if (exists)
                return;

            context.PlanFeatures.Add(new PlanFeature(planId, definition.Id, isEnabled: true, includedQuota));
        }

        private static async Task EnsureLegacyOverridesAsync(
            AppDbContext context,
            Dictionary<string, FeatureDefinition> definitions,
            DateTime now)
        {
            // İlk katalog kurulumu sonrasında açılan işletmeler eski müşteri sayılmaz.
            var cutoff = definitions[FeatureCodes.SmsReminder].CreatedAt;
            var businessIds = await context.Businesses
                .Where(b => !b.IsDeleted && b.CreatedAt <= cutoff)
                .Select(b => b.Id)
                .ToListAsync();

            if (businessIds.Count == 0)
                return;

            var legacyFeatureIds = FeatureCodes.LegacyPremiumCodes
                .Where(code => definitions.ContainsKey(code))
                .Select(code => definitions[code].Id)
                .ToList();

            if (legacyFeatureIds.Count == 0)
                return;

            var existing = await context.BusinessFeatureOverrides.IgnoreQueryFilters()
                .Where(o => !o.IsDeleted || o.Reason == LegacyReason)
                .Select(o => new { o.BusinessId, o.FeatureId })
                .ToListAsync();

            var existingSet = existing
                .Select(o => (o.BusinessId, o.FeatureId))
                .ToHashSet();

            var adminId = await context.Users
                .Where(u => !u.IsDeleted)
                .OrderByDescending(u => u.Id == FallbackAdminId)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync() ?? FallbackAdminId;

            var validUntil = now.AddMonths(LegacyMonths);

            foreach (var businessId in businessIds)
            {
                foreach (var featureId in legacyFeatureIds)
                {
                    if (existingSet.Contains((businessId, featureId)))
                        continue;

                    context.BusinessFeatureOverrides.Add(new BusinessFeatureOverride(
                        businessId,
                        featureId,
                        isEnabled: true,
                        quotaOverride: null,
                        validFrom: now,
                        validUntil: validUntil,
                        reason: LegacyReason,
                        grantedBy: adminId));
                }
            }
        }
    }
}
