using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;

namespace Rezervise.Application.Features.Subscriptions.Common
{
    /// <summary>Abonelik modülünün hata üreticileri (kod + Türkçe mesaj).</summary>
    public static class SubscriptionErrors
    {
        /// <summary>Fiyat aralığı çakışma hata kodu (fiyat servisiyle aynı).</summary>
        public const string PricePeriodOverlap = "PRICE_PERIOD_OVERLAP";

        public static Error ProviderNotConfigured()
            => new(
                "PROVIDER_NOT_CONFIGURED",
                "Ödeme sağlayıcısı yapılandırılmadı. Merchant bilgileri tanımlandığında işlem yapılabilir.");

        public static Error PriceOverlap(string? detail = null)
            => new(
                "PRICE_PERIOD_OVERLAP",
                "Aynı plan ve dönem için bu tarih aralığı başka bir fiyatla çakışıyor.",
                detail);

        public static Error RefundNotAllowed(string message)
            => new("REFUND_NOT_ALLOWED", message);

        public static Error SubscriptionNotFound()
            => new("SUBSCRIPTION_NOT_FOUND", "Abonelik bulunamadı.");

        /// <summary>Hedef paket için geçerli fiyat satırı yok.</summary>
        public static Error PlanPriceNotFound()
            => new(
                "PLAN_PRICE_NOT_FOUND",
                "Seçilen paket ve dönem için geçerli bir fiyat tanımlı değil.");

        /// <summary>Alt paket, mevcut aktif personel sayısını karşılamıyor.</summary>
        public static Error PlanEmployeeLimitExceeded(int activeEmployeeCount, int targetMaxEmployeeCount)
            => new(
                "PLAN_EMPLOYEE_LIMIT_EXCEEDED",
                $"Aktif personel sayınız ({activeEmployeeCount}) seçilen paketin kapasitesini "
                    + $"({targetMaxEmployeeCount}) aşıyor. Önce personel sayısını azaltın.");

        public static Error TrialExtensionRequiresReason()
            => new("TRIAL_EXTENSION_REQUIRES_REASON", "Trial uzatma gerekçesi zorunludur.");

        public static Error ProviderFailure(string? code, string? message)
            => new(
                string.IsNullOrWhiteSpace(code) ? "PAYMENT_FAILED" : code!,
                string.IsNullOrWhiteSpace(message) ? "Ödeme alınamadı." : message!);
    }

    /// <summary>Entity → DTO dönüşümleri.</summary>
    public static class SubscriptionMapping
    {
        public static SubscriptionSummaryDto ToSummary(
            BusinessSubscription subscription,
            SubscriptionPlan? plan,
            DateTime now,
            IReadOnlyList<AddOnSummaryDto>? addOns = null,
            decimal? totalNetAmount = null,
            decimal? totalVatAmount = null,
            decimal? totalGrossAmount = null)
            => new()
            {
                Id = subscription.Id,
                BusinessId = subscription.BusinessId,
                PlanId = subscription.PlanId,
                PlanName = plan?.Name ?? string.Empty,
                Status = subscription.Status,
                BillingPeriod = subscription.BillingPeriod,
                StartAt = subscription.StartAt,
                TrialEndsAt = subscription.TrialEndsAt,
                CurrentPeriodStart = subscription.CurrentPeriodStart,
                CurrentPeriodEnd = subscription.CurrentPeriodEnd,
                CancelEffectiveAt = subscription.CancelEffectiveAt,
                NetAmount = subscription.LockedNetAmount,
                VatRate = subscription.LockedVatRate,
                GrossAmount = subscription.LockedGrossAmount,
                Currency = subscription.Currency,
                AutoRenew = subscription.AutoRenew,
                HasAccess = subscription.IsActiveAt(now),
                AddOns = addOns ?? Array.Empty<AddOnSummaryDto>(),
                TotalNetAmount = totalNetAmount,
                TotalVatAmount = totalVatAmount,
                TotalGrossAmount = totalGrossAmount
            };

        public static AddOnDto ToAddOn(
            BusinessFeatureAddOn addOn,
            FeatureDefinition? feature)
        {
            var totalNet = Money.Round(addOn.UnitNetAmount * addOn.Quantity);
            var totalVat = Money.VatFromNet(totalNet, addOn.VatRate);
            var totalGross = Money.Round(totalNet + totalVat);

            return new AddOnDto
            {
                Id = addOn.Id,
                BusinessId = addOn.BusinessId,
                FeatureId = addOn.FeatureId,
                FeatureCode = feature?.Code ?? string.Empty,
                FeatureName = feature?.Name ?? string.Empty,
                BillingPeriod = addOn.BillingPeriod,
                NextQuantity = addOn.NextQuantity,
                Quantity = addOn.Quantity,
                UnitNetAmount = addOn.UnitNetAmount,
                VatRate = addOn.VatRate,
                UnitGrossAmount = addOn.UnitGrossAmount,
                TotalNetAmount = totalNet,
                TotalVatAmount = totalVat,
                TotalGrossAmount = totalGross,
                Currency = addOn.Currency,
                StartsAt = addOn.StartsAt,
                EndsAt = addOn.EndsAt,
                CancelledAt = addOn.CancelledAt,
                CancelAtPeriodEnd = addOn.CancelAtPeriodEnd,
                Status = addOn.Status,
                PurchasedBy = addOn.PurchasedBy,
                CreatedAt = addOn.CreatedAt
            };
        }

        public static AddOnSummaryDto ToAddOnSummary(
            BusinessFeatureAddOn addOn,
            FeatureDefinition? feature)
        {
            var totalNet = Money.Round(addOn.UnitNetAmount * addOn.Quantity);
            var totalVat = Money.VatFromNet(totalNet, addOn.VatRate);
            var totalGross = Money.Round(totalNet + totalVat);

            return new AddOnSummaryDto
            {
                Id = addOn.Id,
                FeatureCode = feature?.Code ?? string.Empty,
                FeatureName = feature?.Name ?? string.Empty,
                BillingPeriod = addOn.BillingPeriod,
                NextQuantity = addOn.NextQuantity,
                Quantity = addOn.Quantity,
                UnitNetAmount = addOn.UnitNetAmount,
                VatRate = addOn.VatRate,
                TotalNetAmount = totalNet,
                TotalVatAmount = totalVat,
                TotalGrossAmount = totalGross,
                Currency = addOn.Currency,
                StartsAt = addOn.StartsAt,
                EndsAt = addOn.EndsAt,
                CancelAtPeriodEnd = addOn.CancelAtPeriodEnd,
                Status = addOn.Status
            };
        }

        public static AddOnPriceDto ToAddOnPrice(FeaturePrice price)
        {
            var vatAmount = Money.Round(price.GrossAmount - price.NetAmount);

            return new AddOnPriceDto
            {
                PriceId = price.Id,
                BillingPeriod = price.BillingPeriod,
                NetAmount = price.NetAmount,
                VatRate = price.VatRate,
                VatAmount = vatAmount,
                GrossAmount = price.GrossAmount,
                Currency = price.Currency,
                ValidFrom = price.ValidFrom,
                ValidTo = price.ValidTo
            };
        }

        public static SubscriptionPaymentLineDto ToPaymentLine(SubscriptionPaymentLine line)
            => new()
            {
                Id = line.Id,
                PaymentId = line.PaymentId,
                LineType = line.LineType,
                FeatureId = line.FeatureId,
                BusinessFeatureAddOnId = line.BusinessFeatureAddOnId,
                Description = line.Description,
                Quantity = line.Quantity,
                UnitNetAmount = line.UnitNetAmount,
                NetAmount = line.NetAmount,
                VatRate = line.VatRate,
                VatAmount = line.VatAmount,
                GrossAmount = line.GrossAmount
            };

        public static SubscriptionPaymentDto ToPayment(
            SubscriptionPayment payment,
            IEnumerable<SubscriptionPaymentLine>? lines = null)
            => new()
            {
                Id = payment.Id,
                BusinessId = payment.BusinessId,
                SubscriptionId = payment.SubscriptionId,
                Status = payment.Status,
                BillingPeriod = payment.BillingPeriod,
                NetAmount = payment.NetAmount,
                VatRate = payment.VatRate,
                VatAmount = payment.VatAmount,
                GrossAmount = payment.GrossAmount,
                Currency = payment.Currency,
                PeriodStart = payment.PeriodStart,
                PeriodEnd = payment.PeriodEnd,
                PaidAt = payment.PaidAt,
                Provider = payment.Provider,
                ProviderTransactionId = payment.ProviderTransactionId,
                IsRefund = payment.IsRefund,
                RefersToPaymentId = payment.RefersToPaymentId,
                InvoiceStatus = payment.InvoiceStatus,
                InvoiceNumber = payment.InvoiceNumber,
                Lines = lines?.Select(ToPaymentLine).ToList() ?? new List<SubscriptionPaymentLineDto>()
            };

        public static AutoPaymentMandateDto ToMandate(AutoPaymentMandate mandate)
            => new()
            {
                Id = mandate.Id,
                BusinessId = mandate.BusinessId,
                SubscriptionId = mandate.SubscriptionId,
                Provider = mandate.Provider,
                Status = mandate.Status,
                ProviderReference = mandate.ProviderReference,
                CancelledAt = mandate.CancelledAt,
                LastChargedAt = mandate.LastChargedAt
            };
    }
}
