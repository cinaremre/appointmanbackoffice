using MediatR;
using Microsoft.Extensions.Configuration;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using System.Data;
using System.Security.Cryptography;
using System.Text;

namespace Rezervise.Application.Features.Capacity;

public record BundleOrder(string Version, bool Confirm);
public record Offers(Guid BusinessId, string? Trial = null, string? Bundle = null, BundleOrder? Order = null, string? Key = null) : IRequest<Result<object>>;
public record BundleLine(Guid FeatureId, Guid PriceId, string Code, string Name, decimal Net, decimal VatRate, decimal Gross, string Currency);
public record PackageQuote(string Code, string Name, string Version, decimal Total, string Currency, BundleLine[] Lines, string[] Included);
public record TrialOption(string Code, string Name, int Days, int? Quota, DateTime? EndsAt, bool Eligible, bool Running);
public record OfferList(TrialOption[] Trials, PackageQuote[] Bundles, EnumBillingPeriod Period);

public sealed class OffersHandler(CapacityScope scope, IUnitOfWork db, IDateTimeService clock, IPaymentProvider provider, IConfiguration config)
    : IRequestHandler<Offers, Result<object>>
{
    public static readonly (string Code, string Name, string[] Codes)[] Packages =
    [
        ("fill","Doluluk",[FeatureCodes.WaitlistAutomation, FeatureCodes.DynamicPricing, FeatureCodes.AdvancedReporting]),
        ("contact","İletişim",[FeatureCodes.SmsReminder,FeatureCodes.WhatsAppReminder]),
        ("loyalty","Müşteri sadakati",[FeatureCodes.RecurringAppointments,FeatureCodes.ReengagementAutomation,FeatureCodes.ReviewReply]),
        ("operations","Operasyon",[FeatureCodes.ResourceCapacity,FeatureCodes.GroupBookings,FeatureCodes.WalkInQueue]),
        ("finance","Finans",[FeatureCodes.CashManagement,FeatureCodes.StockManagement,FeatureCodes.CommissionManagement,FeatureCodes.ServicePackages]),
        ("all","Tüm eklentiler",[])
    ];

    public async Task<Result<object>> Handle(Offers q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, null, ct, true);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        if (q.Bundle != null && (q.Order?.Confirm != true || string.IsNullOrWhiteSpace(q.Key) || q.Key.Length > 128))
            return Result<object>.Failure(Error.Validation("Açık onay ve işlem anahtarı gereklidir."));
        if (q.Bundle == null && q.Trial == null) return await Resolve(q, ct);
        return await db.ExecuteInTransactionAsync(token => Resolve(q, token), IsolationLevel.Serializable, ct);
    }

    private async Task<Result<object>> Resolve(Offers q, CancellationToken ct)
    {
        var id = q.BusinessId;
        var now = clock.UtcNow;
        var paymentId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"bundle/{id:N}/{scope.Actor:N}/{q.Key}")).AsSpan(0, 16));
        var payments = db.Repository<SubscriptionPayment>();
        var lines = db.Repository<SubscriptionPaymentLine>();
        if (q.Bundle != null && await payments.GetByIdAsync(paymentId, ct) is { } previous)
        {
            var saved = await lines.FindAsync(x => x.PaymentId == paymentId && !x.IsDeleted, ct);
            if (previous.BusinessId != id || previous.Status != EnumSubscriptionPaymentStatus.Paid || !saved.Any() ||
                saved.Any(x => !x.Description.StartsWith($"{q.Bundle}/{q.Order!.Version} ", StringComparison.Ordinal)))
                return Result<object>.Failure(Error.Conflict("Önceki işlem başarısız veya farklı bir siparişe ait."));
            return Result<object>.Success(new { PaymentId = previous.Id, Total = previous.GrossAmount });
        }
        var sub = (await db.Repository<BusinessSubscription>().FindAsync(x => x.BusinessId == id && !x.IsDeleted, ct))
            .Where(x => x.IsActiveAt(now)).OrderByDescending(x => x.StartAt).FirstOrDefault();
        if (sub == null || (sub.CurrentPeriodEnd ?? sub.EndAt) is not DateTime end || end <= now)
            return Result<object>.Failure(Error.Conflict("Etkin abonelik gerekli."));
        var products = await db.Repository<FeatureDefinition>().FindAsync(x => !x.IsDeleted && x.IsActive && x.Kind == FeatureKind.AddOn, ct);
        var plans = await db.Repository<PlanFeature>().FindAsync(x => !x.IsDeleted && x.PlanId == sub.PlanId && x.IsEnabled, ct);
        var addons = db.Repository<BusinessFeatureAddOn>();
        var bought = await addons.FindAsync(x => !x.IsDeleted && x.BusinessId == id && (x.Status == BusinessFeatureAddOnStatus.Active ||
            x.Status == BusinessFeatureAddOnStatus.CoveredByPlan || x.Status == BusinessFeatureAddOnStatus.Scheduled), ct);
        var overrides = await db.Repository<BusinessFeatureOverride>().FindAsync(x => x.BusinessId == id && !x.IsDeleted, ct);
        var granted = overrides.Where(x => x.IsActiveAt(now)).Select(x => x.FeatureId).ToHashSet();
        var covered = plans.Select(x => x.FeatureId).Concat(bought.Select(x => x.FeatureId)).ToHashSet();
        var prices = (await db.Repository<FeaturePrice>().FindAsync(x => !x.IsDeleted && x.BillingPeriod == sub.BillingPeriod, ct))
            .Where(x => x.IsValidAt(now)).GroupBy(x => x.FeatureId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ValidFrom).First());
        var repo = db.Repository<FeatureTrial>();
        var trials = await repo.FindAsync(x => x.BusinessId == id && !x.IsDeleted, ct);
        var options = new List<TrialOption>();
        var available = new List<BundleLine>();
        foreach (var product in products.OrderBy(x => x.Code, StringComparer.Ordinal))
        {
            var trial = trials.FirstOrDefault(x => x.FeatureId == product.Id);
            var active = trial?.Active(now) == true && !covered.Contains(product.Id) && !granted.Contains(product.Id);
            if (covered.Contains(product.Id) || granted.Contains(product.Id) || !prices.TryGetValue(product.Id, out var price)) continue;
            var days = config["Trials:" + product.Code + ":Days"] switch { "14" => 14, "0" => 0, _ => 7 };
            int? credits = product.Unit == FeatureUnit.Message || product.DefaultQuota.HasValue ?
                Math.Min(product.DefaultQuota ?? 10, int.TryParse(config["Trials:" + product.Code + ":Credits"], out var n) ? Math.Clamp(n, 1, 100) : 10) : null;
            var eligible = trial == null && days > 0;
            options.Add(new TrialOption(product.Code, product.Name, days, trial?.Quota ?? credits, trial?.EndsAt, eligible, active));
            if (q.Trial == product.Code && eligible)
            {
                var newTrial = new FeatureTrial { BusinessId = id, FeatureId = product.Id, StartsAt = now, EndsAt = now.AddDays(days), Quota = credits };
                await repo.AddAsync(newTrial, ct);
                await db.SaveChangesAsync(ct);
                return Result<object>.Success(new { newTrial.EndsAt, newTrial.Quota });
            }
            available.Add(new(product.Id, price.Id, product.Code, product.Name, price.NetAmount, price.VatRate, price.GrossAmount, price.Currency));
        }
        if (q.Trial != null) return Result<object>.Failure(Error.Conflict("Bu özellik daha önce denendi, kapsamda veya denemeye kapalı."));
        var bundles = new List<PackageQuote>();
        foreach (var p in Packages)
        {
            var selected = available.Where(x => p.Code == "all" || p.Codes.Contains(x.Code)).ToArray();
            if (selected.Length == 0 || selected.Any(x => x.Currency != selected[0].Currency || x.Net <= 0)) continue;
            var version = Messaging.Digest($"{id}/{sub.Id}/{p.Code}/{end.Ticks}/" + string.Join(",", selected.Select(x => x.PriceId.ToString("N"))));
            var included = products.Where(x => (p.Code == "all" || p.Codes.Contains(x.Code)) && covered.Contains(x.Id)).Select(x => x.Name).ToArray();
            bundles.Add(new(p.Code, p.Name, version, selected.Sum(x => x.Gross), selected[0].Currency, selected, included));
        }
        if (q.Bundle == null) return Result<object>.Success(new OfferList(options.ToArray(), bundles.ToArray(), sub.BillingPeriod));
        var quote = bundles.SingleOrDefault(x => x.Code == q.Bundle && x.Version == q.Order!.Version);
        if (quote == null) return Result<object>.Failure(Error.Conflict("Teklif güncellendi. Paket içeriğini yeniden kontrol edin."));
        var payment = new SubscriptionPayment(paymentId, id, sub.Id, null, quote.Lines.Sum(x => x.Net), quote.Lines[0].VatRate, quote.Total,
            quote.Currency, sub.BillingPeriod, now, end, provider.Name);
        await payments.AddAsync(payment, ct);
        var added = new List<BusinessFeatureAddOn>();
        foreach (var item in quote.Lines)
        {
            var addon = new BusinessFeatureAddOn(Guid.NewGuid(), id, item.FeatureId, item.PriceId, sub.BillingPeriod, 1, item.Net, item.VatRate,
                item.Gross, item.Currency, now, end, scope.Actor);
            added.Add(addon);
            await addons.AddAsync(addon, ct);
            await lines.AddAsync(new SubscriptionPaymentLine(payment.Id, SubscriptionPaymentLineType.AddOn,
                $"{quote.Code}/{quote.Version} {item.Code}", 1, item.Net, item.VatRate, item.FeatureId, addon.Id), ct);
        }
        await db.SaveChangesAsync(ct);
        var result = await provider.ChargeAsync(new PaymentChargeRequest(id, sub.Id, quote.Total, quote.Currency, $"PACKAGE-{paymentId:N}", quote.Name), ct);
        if (!result.IsSuccess)
        {
            payment.MarkFailed(result.ErrorMessage);
            foreach (var item in added) item.Expire(now);
            await db.SaveChangesAsync(ct);
            return Result<object>.Failure(Error.BusinessRule("Paket ödemesi tamamlanamadı."));
        }
        payment.MarkPaid(result.TransactionId, now);
        foreach (var t in trials.Where(t => t.Active(now) && added.Any(x => x.FeatureId == t.FeatureId))) t.EndsAt = now;
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(new { PaymentId = payment.Id, quote.Total });
    }
}
