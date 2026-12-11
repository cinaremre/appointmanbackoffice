# Abonelik Modülü — Veri Modeli ve API Sözleşmesi

Bu doküman, abonelik modülünün veri modelini, iş kurallarını ve mobil /
backoffice API uçlarını tek yerde tanımlar. Kodda kuralın tek kaynağı
`ISubscriptionPricingService`, para yuvarlamasının tek kaynağı
`Rezervise.Domain.Common.Money` sınıfıdır.

## 1. İş Kuralları (tek kaynak)

| Kural | Tanım |
| --- | --- |
| Para birimi | `TRY`. Tüm tutarlar `decimal`. |
| Yuvarlama | 2 hane, `MidpointRounding.AwayFromZero`. Tek yer: `Money.Round`. |
| KDV | Oran % olarak girilir. KDV hariç tutar + KDV = KDV dahil tutar. Oran veya tutar girildiğinde diğerleri servis tarafından hesaplanır. |
| Fiyat geçerliliği | `[ValidFrom, ValidTo)`. Aynı plan + dönem için tarih aralıkları çakışamaz. |
| Grandfathering | Abone, satın aldığı fiyatı dönem sonuna kadar korur (`Locked*` + `PriceLockedUntil`). Yeni dönemde o gün geçerli fiyat uygulanır. |
| Trial | Varsayılan gün sayısı `Subscription.DefaultTrialDays` sistem ayarından okunur (varsayılan 14). Bireysel uzatma yalnızca admin yapar ve `SubscriptionTrialExtensions` + `AdminAuditLogs` kaydı üretir. |
| İptal | İçinde bulunulan ayın sonu itibarıyla erişim durur (`CancelEffectiveAt`). Kayıt silinmez. |
| İade | Aylıkta iade yok. Yıllıkta kullanılmayan tam ay × (yıllık KDV dahil fiyat / 12). Kural `ISubscriptionPricingService.CalculateRefund`. |
| Dondurma | Yoktur. |
| Ödeme sağlayıcısı | `IPaymentProvider` arkasında Masterpass. `MERCHANT_ID`, `API_KEY`, `SECRET`, `BASE_URL` yoksa `PROVIDER_NOT_CONFIGURED` döner; sistem çökmez. |
| Denetim | Fiyat/paket değişikliği, trial uzatma, durum değişikliği, iptal `AdminAuditLogs`'a yazılır. |
| Veri silme | Kullanıcı/işletme/abonelik fiziksel silinmez; durum değişir. |

## 2. Veri Modeli

### 2.1 Mevcut tablolar (genişletildi)

**SubscriptionPlans**
- `Id`, `Name`, `Price` (eski alan, geriye uyumluluk), `Currency`, `BillingPeriod`, `IsActive`
- `CreatedAt`, `UpdatedAt`, `IsDeleted`, `RowVersion`

**BusinessSubscriptions**
- `BusinessId`, `PlanId`, `Status`, `BillingPeriod`
- `StartAt`, `EndAt`
- `TrialStartedAt?`, `TrialEndsAt?`
- `CurrentPeriodStart?`, `CurrentPeriodEnd?`
- `PlanPriceId?`, `LockedNetAmount?`, `LockedVatRate?`, `LockedGrossAmount?`, `PriceLockedUntil?`
- `AutoRenew` (varsayılan `true`)
- `CancelledAt?`, `CancelEffectiveAt?`, `SuspendedAt?`, `ResumedAt?`
- `RowVersion`

Durumlar: `Trial`, `Active`, `PastDue`, `Cancelled`, `Suspended` (+ eski `Expired`).

### 2.2 Yeni tablolar

**SubscriptionPlanPrices** — fiyat geçerlilik aralığı
- `PlanId`, `BillingPeriod`
- `NetAmount`, `VatRate`, `GrossAmount`, `Currency`
- `ValidFrom`, `ValidTo?`, `IsActive`
- Benzersiz indeks: `(PlanId, BillingPeriod, ValidFrom)`; çakışma kontrolü servis + indeks.

**SubscriptionPayments** — ödeme geçmişi ve fatura kuyruğu
- `BusinessId`, `SubscriptionId`, `PlanPriceId?`
- `NetAmount`, `VatRate`, `VatAmount`, `GrossAmount`, `Currency`, `BillingPeriod`
- `PeriodStart`, `PeriodEnd`
- `Status` (`Pending`, `Paid`, `Failed`, `Refunded`, `PartiallyRefunded`)
- `Provider`, `ProviderTransactionId?`, `PaidAt?`, `FailureReason?`
- `IsRefund`, `RefersToPaymentId?`
- `InvoiceStatus` (`NotRequired`, `Pending`, `Queued`, `Invoiced`, `Failed`), `InvoiceQueuedAt?`, `InvoiceNumber?`, `InvoiceIssuedAt?`

**AutoPaymentMandates** — otomatik ödeme talimatı
- `BusinessId`, `SubscriptionId?`, `Provider`
- `Status` (`PendingProviderSetup`, `Active`, `Cancelled`, `Failed`)
- `ProviderReference?`, `CreatedByUserId`, `CancelledByUserId?`, `CancelledAt?`, `LastChargedAt?`

**SubscriptionTrialExtensions** — trial uzatma denetim izi (append-only)
- `SubscriptionId`, `BusinessId`
- `PreviousTrialEndsAt`, `NewTrialEndsAt`, `ExtendedDays`
- `Reason`, `ExtendedByUserId`

**SystemSettings** — sistem ayarları
- `Key` (benzersiz), `Value`, `Description?`
- Seed: `Subscription.DefaultTrialDays = 14`

## 3. API Uçları

### 3.1 Mobil — kullanıcı / işletme sahibi (`/api/subscription`)

| Metot | Yol | Yetki | Açıklama |
| --- | --- | --- | --- |
| GET | `/plans` | Kimlik doğrulamalı | Geçerli tarihte satın alınabilir paketler ve fiyat dökümü. |
| GET | `/me?businessId=` | BusinessOwner | İşletmenin aboneliği, kilitli fiyatı ve dönem bilgisi. |
| POST | `/purchase` | BusinessOwner | Mobil ödeme. Sağlayıcı yoksa `PROVIDER_NOT_CONFIGURED`. |
| GET | `/me/payments?businessId=` | BusinessOwner | Ödeme/iade geçmişi. |
| POST | `/me/cancel` | BusinessOwner | Ay sonu itibarıyla iptal. |
| POST | `/me/refund` | BusinessOwner | Yıllık abonelikte iade talebi; aylıkta reddedilir. |

### 3.2 Backoffice — işletme sahibi (`/api/v1/owner`)

| Metot | Yol | Açıklama |
| --- | --- | --- |
| GET | `/businesses/{businessId}/subscription` | Abonelik özeti. |
| GET | `/businesses/{businessId}/subscription/payments` | Ödeme geçmişi. |
| GET | `/businesses/{businessId}/subscription/mandates` | Otomatik ödeme talimatları. |
| POST | `/businesses/{businessId}/subscription/mandates` | Talimat oluştur (sağlayıcı yoksa `PendingProviderSetup`). |
| DELETE | `/businesses/{businessId}/subscription/mandates/{mandateId}` | Talimatı iptal et. |

### 3.3 Backoffice — sistem admini (`/api/v1/admin`)

| Metot | Yol | Permission | Açıklama |
| --- | --- | --- | --- |
| GET | `/subscription-plans` | `subscription.read` | Planlar + geçerli fiyatlar. |
| POST | `/subscription-plans` | `subscription.update` | Plan oluştur; ilk fiyat satırı KDV hariç plan fiyatından üretilir. |
| POST | `/subscription-plans/{planId}/prices` | `subscription.update` | Fiyat tanımla; KDV/çakışma kuralları serviste. |
| PUT | `/subscription-prices/{priceId}` | `subscription.update` | Fiyat güncelle. |
| GET | `/subscription-settings` | `subscription.read` | Abonelik ayarları (varsayılan trial gün sayısı). |
| PUT | `/subscription-settings/trial-days` | `subscription.update` | Varsayılan trial gün sayısını güncelle (loglanır). |
| GET | `/subscription-billing-queue` | `subscription.read` | Ödemesi alınmış, faturası kesilecek aboneler. |
| POST | `/subscription-billing-queue/{paymentId}/invoice` | `subscription.update` | Faturayı kesildi olarak işaretle. |
| GET | `/subscriptions/{subscriptionId}` | `subscription.read` | Abonelik detayı. |
| POST | `/subscriptions/{subscriptionId}/trial/extend` | `subscription.update` | Trial uzat (gerekçe zorunlu, loglanır). |
| POST | `/subscriptions/{subscriptionId}/cancel` | `subscription.update` | Admin iptali (ay sonu). |
| POST | `/subscriptions/{subscriptionId}/suspend` | `subscription.update` | Askıya al. |
| POST | `/subscriptions/{subscriptionId}/resume` | `subscription.update` | Kaldığı yerden devam ettir. |
| POST | `/subscription-plans/{planId}/price-change-notification` | `subscription.update` | Aylık fiyat değişikliğinden etkilenecek abonelere push tetikle. |

### 3.4 Hata kodları

| Kod | HTTP | Anlam |
| --- | --- | --- |
| `PROVIDER_NOT_CONFIGURED` | 409 | Masterpass env değişkenleri eksik. |
| `PRICE_PERIOD_OVERLAP` | 409 | Aynı plan/dönem için tarih çakışması. |
| `REFUND_NOT_ALLOWED` | 400 | Aylık abonelikte iade veya kullanılmış dönem. |
| `SUBSCRIPTION_NOT_FOUND` | 404 | Abonelik yok. |
| `TRIAL_EXTENSION_REQUIRES_REASON` | 400 | Gerekçesiz trial uzatma. |
