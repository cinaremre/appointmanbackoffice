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
| Personel limiti | Paket `MaxEmployeeCount` kadar **aktif ve silinmemiş** personel barındırır. İşletme sahibi de personel listesinde olduğundan sayıya dahildir. Limit dolmuşsa yeni personel `EMPLOYEE_LIMIT_EXCEEDED` ile reddedilir. |
| Personel yaşam döngüsü | Pasifleştirilen personel `DeactivatedAt` ile işaretlenir ve **yeniden aktifleştirilemez**. Yeniden işe alımda yeni personel kaydı açılır; aynı isim yalnızca aktif personelde çakışma sayılır, telefon numarası engel değildir. Personel başka işletmede çalışmaya devam edebilir. |
| Paket geçişi | Üst paket: hedef bedel Masterpass ile tahsil edilir, ödeme başarılıysa eski abonelik kapatılıp yenisi aktive edilir. Aylık alt paket: dönem sonuna gelecek tarihli abonelik planlanır ve mevcut abonelik o tarihte iptal edilir. Yıllık alt paket: kullanılmayan süre kredisi yeni yıllık fiyattan düşülür, kalan fark Masterpass ile tahsil edilir. Alt paket mevcut aktif personel sayısını karşılamalıdır. |
| Dondurma | Yoktur. |
| Ödeme sağlayıcısı | `IPaymentProvider` arkasında Masterpass. `MERCHANT_ID`, `API_KEY`, `SECRET`, `BASE_URL` yoksa üretim/hazırlık ortamlarında `PROVIDER_NOT_CONFIGURED` döner; sistem çökmez. |
| Ödeme simülasyonu | Development/Test ortamlarında merchant bilgileri henüz yoksa tahsilat ve iade işlemleri başarılı kabul edilir. Dönen işlem kimliği `SIM-` ile başlar, böylece gerçek tahsilatlardan ayırt edilir. Bilgiler tanımlandığında gerçek Masterpass çağrısı yapılır. |
| Denetim | Fiyat/paket değişikliği, trial uzatma, durum değişikliği, iptal `AdminAuditLogs`'a yazılır. |
| Veri silme | Kullanıcı/işletme/abonelik fiziksel silinmez; durum değişir. |

## 2. Veri Modeli

### 2.1 Mevcut tablolar (genişletildi)

**SubscriptionPlans**
- `Id`, `Name`, `Price` (eski alan, geriye uyumluluk), `Currency`, `BillingPeriod`, `IsActive`
- `MaxEmployeeCount` — paketin izin verdiği en fazla aktif personel sayısı (en az 1; varsayılan 1)
- `CreatedAt`, `UpdatedAt`, `IsDeleted`, `RowVersion`

**Employees** (genişletildi)
- `DeactivatedAt?` — işten ayrılma anı (UTC). Doluysa kayıt yeniden aktifleştirilemez.
- `DeactivationReason?` — işten ayrılma gerekçesi.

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

### 2.3 Seed verisi

Seed yalnızca Development/Test ortamlarında çalışır ve idempotenttir.

- İki demo paket oluşturulur: **Başlangıç** (3 personel) ve **Kurumsal** (20 personel).
- Her paket için aylık ve yıllık KDV hariç fiyat satırı eklenir.
- Seed ile gelen tüm işletmelere, aboneliği yoksa **Kurumsal** pakette **1 yıllık** abonelik tanımlanır; dönem `şimdi → +1 yıl` aralığıdır ve yıllık fiyat kilitlenir. Var olan abonelikler değiştirilmez.

## 3. API Uçları

### 3.1 Mobil — kullanıcı / işletme sahibi (`/api/subscription`)

| Metot | Yol | Yetki | Açıklama |
| --- | --- | --- | --- |
| GET | `/plans` | Kimlik doğrulamalı | Geçerli tarihte satın alınabilir paketler ve fiyat dökümü. |
| GET | `/me?businessId=` | BusinessOwner | İşletmenin aboneliği, kilitli fiyatı ve dönem bilgisi. |
| POST | `/purchase` | BusinessOwner | Mobil ödeme. Development/Test ortamında sağlayıcı yoksa simüle edilerek başarılı sayılır; diğer ortamlarda `PROVIDER_NOT_CONFIGURED`. |
| GET | `/me/payments?businessId=` | BusinessOwner | Ödeme/iade geçmişi. |
| POST | `/me/change-plan` | BusinessOwner | Üst/alt paket geçişi. Üst pakette fark tahsil edilir; aylık alt paket dönem sonuna planlanır, yıllık alt pakette kalan süre kredisi düşülür. |
| POST | `/me/cancel` | BusinessOwner | Ay sonu itibarıyla iptal. |
| POST | `/me/refund` | BusinessOwner | Yıllık abonelikte iade talebi; aylıkta reddedilir. |

### 3.2 Backoffice — işletme sahibi (`/api/v1/owner`)

| Metot | Yol | Açıklama |
| --- | --- | --- |
| GET | `/businesses/{businessId}/subscription` | Abonelik özeti. |
| GET | `/businesses/{businessId}/subscription/payments` | Ödeme geçmişi. |
| GET | `/businesses/{businessId}/subscription/mandates` | Otomatik ödeme talimatları. |
| POST | `/businesses/{businessId}/subscription/mandates` | Talimat oluştur (Development/Test dışında sağlayıcı yoksa `PendingProviderSetup`). |
| DELETE | `/businesses/{businessId}/subscription/mandates/{mandateId}` | Talimatı iptal et. |

### 3.3 Backoffice — sistem admini (`/api/v1/admin`)

| Metot | Yol | Permission | Açıklama |
| --- | --- | --- | --- |
| GET | `/subscription-plans` | `subscription.read` | Planlar + geçerli fiyatlar. |
| POST | `/subscription-plans` | `subscription.update` | Plan oluştur; personel limiti + aylık/yıllık KDV hariç fiyatlar kabul edilir, her dönem için fiyat satırı üretilir. |
| PUT | `/subscription-plans/{planId}` | `subscription.update` | Plan adı, personel limiti, aktiflik ve aylık/yıllık fiyatları güncelle; fiyat geçmişi korunur. |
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
| `PROVIDER_NOT_CONFIGURED` | 409 | Masterpass env değişkenleri eksik (yalnızca Development/Test dışındaki ortamlarda). |
| `PRICE_PERIOD_OVERLAP` | 409 | Aynı plan/dönem için tarih çakışması. |
| `REFUND_NOT_ALLOWED` | 400 | Aylık abonelikte iade veya kullanılmış dönem. |
| `SUBSCRIPTION_NOT_FOUND` | 404 | Abonelik yok. |
| `TRIAL_EXTENSION_REQUIRES_REASON` | 400 | Gerekçesiz trial uzatma. |
| `EMPLOYEE_LIMIT_EXCEEDED` | 409 | Paketteki personel kapasitesi dolu; yeni personel eklenemez. |
| `EMPLOYEE_REACTIVATION_NOT_ALLOWED` | 409 | İşten ayrılan personel yeniden aktifleştirilemez; yeni kayıt açılmalı. |
| `PLAN_EMPLOYEE_LIMIT_EXCEEDED` | 409 | Alt paket, mevcut aktif personel sayısını karşılamıyor. |
| `PLAN_PRICE_NOT_FOUND` | 400 | Hedef paket/dönem için geçerli fiyat yok. |
