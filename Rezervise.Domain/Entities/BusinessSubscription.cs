using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// İşletmenin bir abonelik planına bağlanması (doküman Modül 14).
    /// Aynı anda tek geçerli abonelik beklenir; yeni atamada eskisi Expired
    /// yapılır. Grandfathering için satın alma anındaki net/KDV/dahil tutarlar
    /// dönem sonuna kadar (<see cref="PriceLockedUntil"/>) kilitlenir.
    /// </summary>
    public class BusinessSubscription : BaseEntity
    {
        public Guid BusinessId { get; private set; }
        public Guid PlanId { get; private set; }
        public DateTime StartAt { get; private set; }

        /// <summary>UTC bitiş anı; null = belirsiz süre.</summary>
        public DateTime? EndAt { get; private set; }

        public EnumSubscriptionStatus Status { get; private set; }
        public EnumBillingPeriod BillingPeriod { get; private set; }

        /// <summary>Satın alınan fiyat satırı (grandfathering kaynağı).</summary>
        public Guid? PlanPriceId { get; private set; }

        public decimal? LockedNetAmount { get; private set; }
        public decimal? LockedVatRate { get; private set; }
        public decimal? LockedGrossAmount { get; private set; }
        public string? Currency { get; private set; }

        /// <summary>Kilitli fiyatın geçerli olduğu dönem sonu (UTC).</summary>
        public DateTime? PriceLockedUntil { get; private set; }

        public DateTime? TrialStartedAt { get; private set; }
        public DateTime? TrialEndsAt { get; private set; }

        public DateTime? CurrentPeriodStart { get; private set; }
        public DateTime? CurrentPeriodEnd { get; private set; }

        public bool AutoRenew { get; private set; }

        public DateTime? CancelledAt { get; private set; }
        public DateTime? CancelEffectiveAt { get; private set; }
        public DateTime? SuspendedAt { get; private set; }
        public DateTime? ResumedAt { get; private set; }

        // Navigation Properties
        public Business Business { get; private set; }
        public SubscriptionPlan Plan { get; private set; }

        private BusinessSubscription() { } // EF Core

        public BusinessSubscription(
            Guid businessId,
            Guid planId,
            DateTime startAt,
            DateTime? endAt = null,
            EnumBillingPeriod billingPeriod = EnumBillingPeriod.Monthly)
            : this(Guid.NewGuid(), businessId, planId, startAt, endAt, billingPeriod)
        {
        }

        public BusinessSubscription(
            Guid id,
            Guid businessId,
            Guid planId,
            DateTime startAt,
            DateTime? endAt = null,
            EnumBillingPeriod billingPeriod = EnumBillingPeriod.Monthly)
            : base(id)
        {
            if (businessId == Guid.Empty)
                throw new ArgumentException("İşletme ID boş olamaz.", nameof(businessId));

            if (planId == Guid.Empty)
                throw new ArgumentException("Plan ID boş olamaz.", nameof(planId));

            if (endAt.HasValue && endAt.Value <= startAt)
                throw new DomainException("Abonelik bitiş tarihi başlangıçtan sonra olmalı.");

            BusinessId = businessId;
            PlanId = planId;
            StartAt = DateTime.SpecifyKind(startAt, DateTimeKind.Utc);
            EndAt = endAt.HasValue
                ? DateTime.SpecifyKind(endAt.Value, DateTimeKind.Utc)
                : null;
            BillingPeriod = billingPeriod;
            Status = EnumSubscriptionStatus.Active;
            AutoRenew = true;
        }

        /// <summary>
        /// Verilen UTC anda abonelik erişimi açık mı?
        /// Trial/Active/PastDue dönem sonuna kadar; Cancelled iptal
        /// yürürlük tarihine kadar erişim verir. Suspended/Expired kapalıdır.
        /// </summary>
        public bool IsActiveAt(DateTime utc)
        {
            if (IsDeleted || StartAt > utc)
                return false;

            return Status switch
            {
                EnumSubscriptionStatus.Active => EndAt is null || utc < EndAt.Value,
                EnumSubscriptionStatus.Trial =>
                    (TrialEndsAt is null || utc < TrialEndsAt.Value)
                    && (EndAt is null || utc < EndAt.Value),
                EnumSubscriptionStatus.PastDue => EndAt is null || utc < EndAt.Value,
                EnumSubscriptionStatus.Cancelled =>
                    CancelEffectiveAt is null || utc < CancelEffectiveAt.Value,
                _ => false
            };
        }

        /// <summary>Trial dönemini başlatır; erişim trial bitişine kadar açıktır.</summary>
        public void StartTrial(DateTime trialEndsAt, DateTime? startedAt = null)
        {
            trialEndsAt = DateTime.SpecifyKind(trialEndsAt, DateTimeKind.Utc);

            if (trialEndsAt <= StartAt)
                throw new DomainException("Trial bitişi abonelik başlangıcından sonra olmalı.");

            Status = EnumSubscriptionStatus.Trial;
            TrialStartedAt = DateTime.SpecifyKind(startedAt ?? DateTime.UtcNow, DateTimeKind.Utc);
            TrialEndsAt = trialEndsAt;
            EndAt = trialEndsAt;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Aboneliği ödenmiş dönemle aktive eder.</summary>
        public void Activate(DateTime periodStart, DateTime periodEnd)
        {
            EnsurePeriod(periodStart, periodEnd);

            Status = EnumSubscriptionStatus.Active;
            CurrentPeriodStart = DateTime.SpecifyKind(periodStart, DateTimeKind.Utc);
            CurrentPeriodEnd = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);
            EndAt = CurrentPeriodEnd;
            CancelledAt = null;
            CancelEffectiveAt = null;
            SuspendedAt = null;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Satın alınan fiyatı dönem sonuna kadar kilitler (grandfathering).
        /// Aynı dönemde fiyat değişse bile abone eski tutarı öder.
        /// </summary>
        public void LockPrice(
            Guid? planPriceId,
            decimal netAmount,
            decimal vatRate,
            decimal grossAmount,
            string currency,
            DateTime periodStart,
            DateTime periodEnd)
        {
            EnsurePeriod(periodStart, periodEnd);

            PlanPriceId = planPriceId;
            LockedNetAmount = netAmount;
            LockedVatRate = vatRate;
            LockedGrossAmount = grossAmount;
            Currency = currency;
            PriceLockedUntil = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Yeni döneme geçer; fiyat kilitleri yeni dönem için tazelenir.</summary>
        public void StartNewPeriod(DateTime periodStart, DateTime periodEnd)
        {
            EnsurePeriod(periodStart, periodEnd);

            CurrentPeriodStart = DateTime.SpecifyKind(periodStart, DateTimeKind.Utc);
            CurrentPeriodEnd = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);
            EndAt = CurrentPeriodEnd;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Yönetici trial uzatması. Yalnızca trial durumundaki abonelikte
        /// çağrılır; yeni bitiş mevcut trial bitişine gün eklenerek bulunur.
        /// </summary>
        public void ExtendTrial(DateTime newTrialEndsAt)
        {
            if (Status != EnumSubscriptionStatus.Trial)
                throw new DomainException("Trial yalnızca deneme dönemindeki abonelikte uzatılabilir.");

            newTrialEndsAt = DateTime.SpecifyKind(newTrialEndsAt, DateTimeKind.Utc);
            var currentEnd = TrialEndsAt ?? EndAt ?? StartAt;

            if (newTrialEndsAt <= currentEnd)
                throw new DomainException("Yeni trial bitişi öncekinden sonra olmalıdır.");

            TrialEndsAt = newTrialEndsAt;
            EndAt = newTrialEndsAt;
            UpdatedAt = DateTime.UtcNow;
        }

        public void MarkPastDue()
        {
            if (Status is EnumSubscriptionStatus.Suspended or EnumSubscriptionStatus.Expired)
                return;

            Status = EnumSubscriptionStatus.PastDue;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Ay sonu itibarıyla iptal; kayıt silinmez, erişim o tarihe kadar sürer.</summary>
        public void Cancel(DateTime cancelledAt, DateTime effectiveAt)
        {
            cancelledAt = DateTime.SpecifyKind(cancelledAt, DateTimeKind.Utc);
            effectiveAt = DateTime.SpecifyKind(effectiveAt, DateTimeKind.Utc);

            if (effectiveAt <= cancelledAt)
                throw new DomainException("İptal yürürlük tarihi iptal anından sonra olmalı.");

            Status = EnumSubscriptionStatus.Cancelled;
            CancelledAt = cancelledAt;
            CancelEffectiveAt = effectiveAt;
            AutoRenew = false;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Yıllık paket değişiminde eski aboneliği kalan süreyle birlikte
        /// hemen kapatır. <see cref="Cancel"/> gelecek tarih ister; bu metot
        /// paket değişiminin anında yürürlüğe girdiği durum içindir.
        /// Daha önce ileri tarihli iptal edilmiş kayıtta yürürlük tarihi
        /// öne çekilir.
        /// </summary>
        public void TerminateForPlanChange(DateTime at)
        {
            at = DateTime.SpecifyKind(at, DateTimeKind.Utc);

            if (Status == EnumSubscriptionStatus.Expired)
                return;

            Status = EnumSubscriptionStatus.Cancelled;
            CancelledAt ??= at;
            CancelEffectiveAt = at;
            AutoRenew = false;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Suspend(DateTime at)
        {
            if (Status == EnumSubscriptionStatus.Suspended)
                return;

            Status = EnumSubscriptionStatus.Suspended;
            SuspendedAt = DateTime.SpecifyKind(at, DateTimeKind.Utc);
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Askıdan dönüş: kaldığı yerden devam eder (trial ise trial).</summary>
        public void Resume(DateTime at)
        {
            var now = DateTime.SpecifyKind(at, DateTimeKind.Utc);

            if (TrialEndsAt.HasValue && now < TrialEndsAt.Value
                && Status is EnumSubscriptionStatus.Suspended or EnumSubscriptionStatus.Trial)
            {
                Status = EnumSubscriptionStatus.Trial;
            }
            else
            {
                Status = EnumSubscriptionStatus.Active;
            }

            SuspendedAt = null;
            ResumedAt = now;
            CancelledAt = null;
            CancelEffectiveAt = null;
            AutoRenew = true;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Yeni atama veya süre dolusu; yalnızca erişimi açık abonelik expire edilir.</summary>
        public void MarkExpired()
        {
            if (Status is EnumSubscriptionStatus.Expired or EnumSubscriptionStatus.Suspended)
                return;

            Status = EnumSubscriptionStatus.Expired;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Geriye uyumluluk: eski iptal çağrısı.</summary>
        public void MarkCancelled()
        {
            if (Status == EnumSubscriptionStatus.Cancelled)
                return;

            var now = DateTime.UtcNow;
            Status = EnumSubscriptionStatus.Cancelled;
            CancelledAt = now;
            CancelEffectiveAt = EndAt ?? now;
            AutoRenew = false;
            UpdatedAt = now;
        }

        private static void EnsurePeriod(DateTime periodStart, DateTime periodEnd)
        {
            if (periodEnd <= periodStart)
                throw new DomainException("Abonelik dönemi bitişi başlangıçtan sonra olmalı.");
        }
    }
}
