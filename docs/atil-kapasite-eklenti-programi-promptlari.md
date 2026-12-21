# AppointMan — Atıl Kapasite & Premium Eklenti Programı
## Yapay Zekaya Kodlatmak İçin Hazır Prompt Seti

> Bu doküman kod değil, **uygulama promptları** içerir. Her prompt tek başına bir AI kodlama ajanına verilebilir.
> Sıra önemlidir: önce **P0** (temel), sonra **P1–P10** (özellikler), en son **C** (mobil uygulama).
> Tüm promptlar mevcut Repo yapısını (`.NET 10`, Clean Architecture, MediatR, FluentValidation, EF Core, React+Vite back office) ve mevcut modülleri (Appointment, Waitlist, Reengagement, Subscriptions, FeatureAccess, Campaign) referans alır.

---

## 0. DEĞİŞMEZ ÜRÜN KARARLARI (her promptun başında geçerlidir)

### 0.1 Gelir modeli sınırı — ÇOK ÖNEMLİ
- Platform **yalnızca kendi üye işletmelerinden** üyelik (plan) ve ek özellik (add-on) ücreti alır.
- **YAPILMAYACAK:**
  - Müşteriden kapora / depozito / ön ödeme almak.
  - No-show cezası, iptal cezası, randevu ücreti tahsil etmek.
  - İşletme adına tahsilat, pazaryeri escrow, müşteri kartı saklama.
  - Randevuya bağlı online ödeme linki üretmek.
  - İşletmenin satış/kasa modülünü platform tahsilatına bağlamak.
- Mevcut `Sale`, `Payment`, `Cash`, `Commission` modülleri **işletmenin kendi iç muhasebesi** olarak kalır; bunlar premium eklenti olabilir ama platform müşteriden para çekmez.
- No-show yönetimi **tahsilatsız** yapılır: teyit akışı, hatırlatma, bekleme listesi, kara liste, güvenilirlik skoru, işletme politikası bilgilendirmesi.
- Ek ücretler **aylık/yıllık tekrar eden abonelik kalemi** olarak faturalanır; tek seferlik müşteri işlemi değildir.

### 0.2 Zorunlu (Core) — ücretsiz, tüm planlarda, kapatılamaz
| Kod | Kapsam |
|---|---|
| `APPOINTMENT_BASIC` | Randevu oluştur/iptal/ertele, uygunluk, çakışma, idempotency |
| `CALENDAR_BASIC` | Çalışma saatleri, izin, özel kapanış, mola |
| `STAFF_SERVICE_BASIC` | Personel, hizmet, personel-hizmet eşlemesi |
| `GUEST_CUSTOMER_BASIC` | Misafir müşteri + zorunlu telefon |
| `NOTIFICATION_BASIC` | E-posta + push hatırlatma (24 saat) |
| `CONFIRMATION_BASIC` | Push/e-posta ile teyit isteme (ücretsiz kanal) |
| `DASHBOARD_BASIC` | Günlük randevu/no-show/doluluk özeti |
| `BLACKLIST_BASIC` | İşletmenin kendi müşterisini engellemesi |
| `REVIEW_BASIC` | Yorum toplama, listeleme |
| `NO_SHOW_RISK_BASIC` | Risk skoru, politika bilgilendirmesi (tahsilatsız) |

> **Mevcut durum notu:** Bugün `FeatureCodes` içinde yalnızca `APPOINTMENT_BASIC` tanımlı ve `BasicDefaults` sadece onu açıyor. Yukarıdaki diğer core kodlar **yeni eklenecek** sabitlerdir; `BasicDefaults` dizisi de buna göre genişletilmelidir. `FeatureDefinition` tablosunda seed edilmiş kayıt yoktur — P0-1 bu boşluğu da kapatır.

### 0.3 Premium (Add-on) — ücretli, işletme bazında aç/kapat
| Kod | Öneri aylık net | Birim / kota | Not |
|---|---:|---|---|
| `SMS_REMINDER` | 299 TL | 500 SMS/ay | Aşım: 99 TL / 250 SMS |
| `WHATSAPP_REMINDER` | 499 TL | 1.000 mesaj/ay | Aşım: 149 TL / 500 mesaj |
| `WAITLIST_AUTOMATION` | 199 TL | — | Otomatik teklif + TTL |
| `REENGAGEMENT_AUTOMATION` | 249 TL | 1.000 mesaj/ay | Otomatik geri kazanım |
| `ADVANCED_REPORTING` | 299 TL | — | Trend, heatmap, RevPASH |
| `DYNAMIC_PRICING` | 249 TL | — | Last-minute indirim (tahsilatsız) |
| `RECURRING_APPOINTMENTS` | 149 TL | — | Seri + otomatik rebooking |
| `RESOURCE_CAPACITY` | 299 TL | — | Oda/koltuk/ekipman |
| `GROUP_BOOKINGS` | 199 TL | — | Grup randevusu |
| `WALKIN_QUEUE` | 149 TL | — | Anlık kuyruk |
| `REVIEW_REPLY` | 99 TL | — | İşletme yorum yanıtı |
| `MARKETING_ATTRIBUTION` | 199 TL | — | Kanal ROI |
| `SERVICE_PACKAGES` | 149 TL | — | Mevcut paket modülü |
| `STOCK_MANAGEMENT` | 149 TL | — | Mevcut stok |
| `CASH_MANAGEMENT` | 149 TL | — | Mevcut kasa |
| `COMMISSION_MANAGEMENT` | 149 TL | — | Mevcut komisyon |
| `DATA_IMPORT` | 99 TL | — | Mevcut import |

> Fiyatlar **başlangıç önerisidir**; back office’ten değiştirilebilir olmalı. Yıllık fiyat = aylık × 10.
> `Kurumsal` plana öneri: `ADVANCED_REPORTING` + `WAITLIST_AUTOMATION` + `SMS_REMINDER` (500 kredi) dahil. `Başlangıç`: yalnızca core.
> **Kod eşlemesi:** `SMS_REMINDER`, `WHATSAPP_REMINDER`, `WAITLIST_AUTOMATION`, `REENGAGEMENT_AUTOMATION`, `ADVANCED_REPORTING`, `SERVICE_PACKAGES`, `STOCK_MANAGEMENT`, `CASH_MANAGEMENT`, `COMMISSION_MANAGEMENT`, `MARKETING_ATTRIBUTION`, `DATA_IMPORT` sabitleri **zaten var** (string değerleri tablodakiyle aynı). `DYNAMIC_PRICING`, `RECURRING_APPOINTMENTS`, `RESOURCE_CAPACITY`, `GROUP_BOOKINGS`, `WALKIN_QUEUE`, `REVIEW_REPLY` yeni sabit olarak eklenecek.

### 0.4 Entitlement önceliği (tek doğruluk kaynağı)
1. Aktif **Admin override** (`BusinessFeatureOverride`) — en yüksek.
2. Aktif **satın alınmış add-on** (`BusinessFeatureAddOn`).
3. **Plan içeriği** (`PlanFeature`).
4. **Core varsayılan** (`FeatureDefinition.Kind == Core` → açık).
5. Aksi halde kapalı.

**İşletme tercihi** (`BusinessFeaturePreference`) yalnızca operasyonel aç/kapat yapar:
- Core kapatılamaz.
- İşletme, hakkı olan opsiyonel özelliği kapatabilir (faturalama devam eder).
- Add-on’u tamamen bitirmek ayrı işlemdir (`cancel`, dönem sonunda biter).

### 0.5 Hata kodları (API sözleşmesi)
| Kod | HTTP | Anlam |
|---|---:|---|
| `FEATURE_NOT_ENABLED` | 403 | İşletme bu özelliğe sahip değil / kapalı |
| `FEATURE_QUOTA_EXCEEDED` | 409 | Dönemsel kota bitti |
| `FEATURE_NOT_IN_PLAN` | 403 | Plan değişikliği bu özelliği düşürür |
| `ADDON_ALREADY_ACTIVE` | 409 | Eklenti zaten aktif |
| `ADDON_NOT_AVAILABLE` | 400 | Eklenti satışta değil |
| `ADDON_CANCEL_SCHEDULED` | 409 | Zaten iptal planlandı |
| `FEATURE_CORE_IMMUTABLE` | 400 | Core kapatılamaz |
| `PLAN_CHANGE_BLOCKED` | 409 | Add-on/limit nedeniyle plan değişemez |

Her hata `Result<T>` + `Error` üzerinden döner; mobil `code` alanına göre upsell gösterir.

---

## 1. UYGULAMA SIRASI (faz planı)

| Faz | Prompt | Çıktı | Tahmini efor |
|---|---|---|---|
| 0 | P0-1, P0-2 | Domain + migration + seed + fiyat/fatura | 1 sprint |
| 0 | P0-3, P0-4, P0-5 | Entitlement API + admin & owner back office | 1 sprint |
| 1 | P1, P7 | Mesajlaşma + teyit + no-show riski (ücretsiz) | 1 sprint |
| 1 | P2 | Bekleme listesi otomasyonu | 0.5 sprint |
| 2 | P3, P4 | Analitik + dinamik fiyat | 1 sprint |
| 2 | P5, P6 | Tekrar randevu + kaynak/grup/walk-in | 1.5 sprint |
| 3 | P8, P9 | Keşif/yorum yanıtı + iç finans otomasyonu | 1 sprint |
| 3 | P10 | API sertleştirme + dokümantasyon | 0.5 sprint |
| 4 | C0–C9 | Mobil uygulama tüketimi | 2 sprint |

> Her fazın sonunda: `dotnet build Rezervise.slnx`, `dotnet test Rezervise.Tests/Rezervise.Tests.csproj`, migration, Swagger, audit ve feature-off regresyon testi zorunlu.

---

## 2. PROMPTLAR

### M0 — Master sistem promptu (her ajan oturumunun başına ekle)

~~~text
Sen kıdemli bir .NET 10 / Clean Architecture geliştiricisisin. Repo: AppointMan (Rezervise.*).
Görev: aşağıdaki özellik promptunu, mevcut mimariyi bozmadan uygulamak.

Zorunlu kurallar:
1. Katmanlar: Domain → Application → Infrastructure → Api.Mobil / Api.BackOffice. Application katmanı Infrastructure'a bağımlı olamaz.
2. Mevcut desenleri kullan: MediatR command/query + handler, FluentValidation, Result<T>/Error, IRepository<T>, IUnitOfWork, ICurrentUserService, CallerAuthorization/EmployeeAuthorizationHelper, IDateTimeService.
3. Tüm kullanıcı mesajları Türkçe; kod/identifier İngilizce; mevcut dosya adlandırma ve K&R stili korunur.
4. Yeni tablo/kolon için EF Core migration üret (`dotnet ef migrations add ... --project Rezervise.Infrastructure --startup-project Rezervise.Infrastructure`), seed idempotent olmalı.
5. Swagger: yeni endpoint'lerde XML summary, ProducesResponseType, örnek request/response.
6. Yetki: işletme kapsamı her zaman ambient JWT'den çözülür; gövdedeki businessId'ye güvenilmez; çapraz kiracı erişimi 403.
7. Feature gating: her yeni özellik `IFeatureAccessService` ile kontrol edilir; hata kodları FEATURE_NOT_ENABLED / FEATURE_QUOTA_EXCEEDED. Feature kapalıyken hiçbir yan etki (mesaj, job, sayaç) oluşmaz.
8. Platform müşteriden tahsilat yapmaz: kapora, no-show cezası, randevu ödemesi, escrow, müşteri kartı YOKTUR. Sadece işletmeden abonelik/add-on ücreti alınır.
9. Test: her handler için happy path + yetki + feature-off + kota + çapraz kiracı; mevcut 705+ test kırılmaz.
10. Bitince raporla: değişen dosyalar, migration adı, yeni endpoint'ler, test sonucu, feature flag davranışı, açık riskler.

Kod yazmadan önce kısa bir plan ver; sonra uygula. Soru sormadan makul varsayımlarla ilerle, varsayımları raporla.
~~~

---

### P0-1 — Entitlement & Add-on temel modeli (Domain + Migration + Seed)

~~~text
Bağlam: Mevcut FeatureDefinition, PlanFeature, BusinessFeatureOverride, FeatureUsage ve FeatureAccessService var.
Eksik: özellik sınıflandırması (core/add-on), işletme tercihi, add-on satın alma kaydı, fiyat geçmişi, seed.

Kapsam:
1) FeatureDefinition'a ekle:
   - FeatureKind Kind (Core=0, AddOn=1)
   - FeatureUnit Unit (None=0, Message=1, Reservation=2, Employee=3)
   - bool IsConfigurable (işletme aç/kapatabilir mi)
   - int? DefaultQuota
   - int SortOrder
   - string? Icon
   - string? GroupName (Randevu, İletişim, Analitik, Operasyon, Finans)
   - Migration + mevcut satırlar için varsayılan Core/None.
2) Yeni entity: BusinessFeaturePreference
   - BusinessId, FeatureId, IsEnabled, UpdatedBy (Guid), UpdatedAt
   - Unique (BusinessId, FeatureId); soft delete yok.
   - Domain kuralı: Core için IsEnabled=false olamaz.
3) Yeni entity: FeaturePrice (add-on fiyat geçmişi; SubscriptionPlanPrice deseni)
   - FeatureId, BillingPeriod, NetAmount, VatRate, GrossAmount, Currency, ValidFrom, ValidTo?, IsActive
   - Aynı (FeatureId, BillingPeriod, ValidFrom) benzersiz; fiyat geçmişi silinmez.
4) Yeni entity: BusinessFeatureAddOn
   - BusinessId, FeatureId, FeaturePriceId, BillingPeriod, Quantity (default 1)
   - Snapshot: UnitNetAmount, VatRate, UnitGrossAmount, Currency
   - StartsAt, EndsAt?, CancelledAt?, CancelAtPeriodEnd (bool), Status (Active/Scheduled/Cancelled/Expired)
   - PurchasedBy, CreatedAt
   - Unique: aynı business+feature için tek aktif/scheduled kayıt.
5) IFeatureAccessService'i genişlet (mevcut imzaları bozmadan):
   - Task<FeatureAccessResult> GetAsync(Guid businessId, string featureCode, CancellationToken)
   - FeatureAccessResult: FeatureId, Code, Name, IsEnabled, Source (Core/Plan/AddOn/Override/Preference/None), Quota, Used, Remaining, CanDisable, IsConfigurable, Unit
   - TryReserveQuotaAsync aynı kalsın; kota aşımında Error kodu döndüren yeni metot: Task<Result> EnsureAndConsumeAsync(...)
6) Öncelik: Override > AddOn > Plan > Core > None. Preference yalnızca erişim varsa ve IsConfigurable ise IsEnabled'ı false yapabilir; Core'da etkisiz.
7) Seed (idempotent):
   - Tüm FeatureCodes sabitleri için FeatureDefinition (Kind, Unit, IsConfigurable, GroupName, SortOrder).
   - Başlangıç planı: yalnız core. Kurumsal: ADVANCED_REPORTING + WAITLIST_AUTOMATION + SMS_REMINDER (quota 500).
   - Add-on fiyatları: doküman §0.3 tablosu (aylık + yıllık×10, KDV %20).
   - Mevcut işletmeler için geriye dönük uyum: bugün kullandıkları premium modüller (stok/kasa/komisyon/paket/import/marketing) için 12 ay geçerli `BusinessFeatureOverride` (IsEnabled=true, Reason="Legacy grandfathered") oluştur; böylece canlıda özellik kaybı olmaz.
8) Testler: öncelik matrisi (override>addon>plan>core), preference sadece opsiyonel, core kapatılamaz, kota, süresi dolmuş override yok sayılır.
9) Rapor: migration adı, seed özeti, geriye dönük uyum kararı.

Kabul kriterleri:
- Mevcut abonelik akışları ve 705+ test bozulmaz.
- `GET /api/features` için veri modeli hazır.
- Canlıya çıkışta hiçbir işletme mevcut özelliğini kaybetmez.
~~~

---

### P0-2 — Add-on fiyatlandırma, satın alma ve faturalama motoru

~~~text
Bağlam: SubscriptionPlanPrice, BusinessSubscription, SubscriptionPayment ve SubscriptionPricingService var.
Hedef: add-on'ları plan fiyatına ek kalem olarak faturalamak. Platform müşteriden tahsilat yapmaz; yalnız işletme aboneliği.

Kapsam:
1) SubscriptionPayment'a alt kalem ekle: SubscriptionPaymentLine
   - PaymentId, LineType (Plan=0, AddOn=1, Proration=2, Discount=3)
   - FeatureId?, BusinessFeatureAddOnId?, Description, Quantity, UnitNetAmount, NetAmount, VatRate, VatAmount, GrossAmount
   - Migration; mevcut payment kayıtları için tek Plan satırı backfill.
2) SubscriptionPricingService:
   - Plan + aktif add-on'ların toplamını hesapla.
   - Yıllık/aylık dönem seçimi; add-on dönemi abonelik dönemiyle hizalı.
   - KDV: her kalem kendi oranıyla; toplam net/vat/gross.
3) Yeni command/query:
   - PurchaseFeatureAddOnCommand (BusinessId ambient, FeatureCode, BillingPeriod, Quantity)
     * Feature satışta mı (FeaturePrice aktif), zaten aktif mi, plan zaten içeriyor mu?
     * Başlangıç: bugün; dönem sonu abonelikle aynı.
     * Fiyat snapshot'ı yaz; feature'ı etkinleştir.
   - CancelFeatureAddOnCommand (BusinessId, AddOnId)
     * Varsayılan: dönem sonunda iptal (CancelAtPeriodEnd=true), hemen kapatma yok.
     * Admin için `immediate=true` + orantılı iade satırı (Proration) opsiyonu.
   - ChangeAddOnQuantityCommand (yalnız metered özellikler; SMS/WhatsApp kredisi)
   - GetMyAddOnsQuery
4) Plan değişikliği entegrasyonu:
   - ChangeSubscriptionPlan: yeni planın içermediği aktif add-on'lar korunur (faturalanmaya devam eder).
   - Plan içinde gelen özellik varsa çift ücret alınmaz; add-on "plan tarafından karşılanıyor" durumuna geçer (Status=CoveredByPlan) ve faturalanmaz; plan düşerse tekrar Active olur.
   - Plan kotası düşerse ve aktif add-on varsa plan değişikliği engellenmez; add-on devam eder.
5) Fatura/ödeme:
   - Mevcut Development/Test simülasyon provider'ını kullan; gerçek sağlayıcı ekleme.
   - Dönem yenilemede: plan + aktif add-on satırları tek payment altında.
   - İade: negatif kayıt değil, IsRefund=true ters kayıt (mevcut desen).
6) API (mobil):
   - POST /api/Subscription/addons
   - DELETE /api/Subscription/addons/{id}
   - PUT  /api/Subscription/addons/{id}/quantity
   - GET  /api/Subscription/me  → plan + addOns[] + totals (net/vat/gross)
7) Back office admin:
   - İşletme aboneliği detayında add-on listesi, dönem, tutar, iptal tarihi.
   - Add-on gelir raporu (feature bazında MRR).
8) Testler: satın alma, çift satın alma, plan kapsaması, iptal dönem sonu, orantılı iade, kota, KDV toplamı, plan değişikliği.

Kabul kriterleri:
- Add-on ücreti plan ücretinden ayrı kalem olarak görünür.
- Müşteriye (son kullanıcıya) hiçbir ödeme/tahsilat akışı eklenmez.
- Mevcut abonelik satın alma/yenileme testleri geçer.
~~~

---

### P0-3 — Mobil API: entitlement, feature gate ve kota

~~~text
Bağlam: Api.Mobil'de SubscriptionController var; IFeatureAccessService mevcut. Feature enforcement henüz hiçbir endpoint'te yok.

Kapsam:
1) Yeni controller: FeaturesController (api/features)
   - GET /api/features
     → işletmenin etkin özellikleri: code, name, description, kind, unit, isEnabled, source, canDisable, quota{included,used,remaining,periodEnd}, addOn{active, price, cancelAtPeriodEnd}
   - GET /api/features/catalog
     → satın alınabilir add-on kataloğu: code, name, description, monthly/yearly net+vat+gross, includedInPlan, purchased, quota
   - PUT /api/features/{code}/preference  body {enabled}
     → yalnız işletme sahibi; Core için 400 FEATURE_CORE_IMMUTABLE; hakkı yoksa 403.
   - GET /api/features/usage?period=YYYY-MM
     → metered kullanım (SMS/WhatsApp mesaj sayısı, rezervasyon sayısı).
2) Yetki: OwnerScope/EmployeeAuthorizationHelper; businessId token'dan. Çalışan yalnızca okuma.
3) Feature gate altyapısı:
   - Application katmanında `FeatureGuard` (veya handler içi ortak metot):
     * EnsureEnabledAsync(businessId, code) → Result
     * ConsumeAsync(businessId, code, quantity) → Result (kota)
   - Hata: Error.Forbidden("FEATURE_NOT_ENABLED", ...) / Error.Conflict("FEATURE_QUOTA_EXCEEDED", ...)
4) Mevcut premium modülleri kademeli koruma altına al:
   - Stock, Cash, Commission, Packages, Imports, Marketing, Reporting, Reengagement, Waitlist
   - İlk sürümde "grandfather" davranışı: seed override sayesinde açık; endpoint'ler artık gerçekten kontrol eder.
   - Feature kapalıyken: 403, yan etki yok, job çalışmaz.
5) Kotalı işlemlerde atomiklik:
   - Kota rezervasyonu ile iş kaydı aynı transaction'da; hata varsa kota geri alınır (veya rezervasyon önce, rollback'te iade).
6) Swagger + örnek yanıtlar; hata kodları dokümante.
7) Testler: feature on/off, kota aşımı, çapraz kiracı, çalışanın yetkisi, Core kapatma reddi, catalog fiyatları.

Kabul kriterleri:
- Feature kapalıyken hiçbir mesaj/kayıt/sayaç oluşmaz.
- Mobil tek çağrıda tüm entitlement + fiyat + kotayı alır.
~~~

---

### P0-4 — Back office (admin): özellik kataloğu, plan matrisi, fiyat, işletme denetimi

~~~text
Bağlam: BackOffice React+Vite+TS. Mevcut sayfalar: features/subscriptions, businesses, finance. AdminSubscriptionController'da features/overrides/usage endpoint'leri var.

Kapsam (API + UI):
1) Admin API (api/v1/admin):
   - GET/POST/PUT /features  (FeatureDefinition CRUD: kind, unit, configurable, group, sort, icon, active)
   - GET/PUT /subscription-plans/{planId}/features
     body: [{featureCode, isEnabled, includedQuota}]
     → plan matrisi; tek istekte tüm matris kaydedilir (transaction).
   - GET/POST/PUT /features/{featureId}/prices
     → fiyat geçmişi; yeni fiyat yeni satır; geçmiş silinmez.
   - GET /businesses/{businessId}/entitlements
     → efektif özellikler + kaynak (core/plan/addon/override/preference) + kota + kullanım.
   - POST /businesses/{businessId}/feature-overrides (mevcut, genişlet)
   - GET /businesses/{businessId}/addons
   - POST /businesses/{businessId}/addons/{id}/cancel (admin immediate / period-end)
   - GET /reports/feature-revenue  → feature bazında MRR, aktif işletme sayısı, kota kullanımı.
2) UI:
   - "Özellikler" sayfası: kategoriye göre kart/liste; core rozeti, add-on fiyatı, aktif işletme sayısı.
   - "Plan Matrisi": satır=özellik, kolon=plan; include switch + kota input; kaydet.
   - "Fiyatlandırma": aylık/yıllık net, KDV, geçerlilik tarihi; geçmiş tablosu.
   - "İşletme > Özellikler" sekmesi: efektif durum, kaynak, kota çubuğu, override ekle/kaldır, add-on ekle/iptal et, audit linki.
   - "Gelir": feature bazında MRR grafiği + tablo.
3) Audit: her değişiklik AdminAudit'e (actor, before/after, reason).
4) Yetki: yalnız platform admin rolleri; finans rolleri yalnız fiyat/gelir okur.
5) Testler: matris kaydetme, fiyat geçmişi, override önceliği, audit, yetki.

Kabul kriterleri:
- Admin, yeni bir add-on'u kod değişikliği olmadan tanımlayıp fiyatlandırabilir.
- Plan matrisi tek ekranda yönetilir.
- İşletme bazında "neden bu özellik açık/kapalı" tek bakışta görünür.
~~~

---

### P0-5 — Back office (owner): eklenti mağazası, aç/kapat, kullanım, fatura

~~~text
Bağlam: BackOffice'te owner sayfaları var (dashboard, appointments, employees, services, finance, reviews...). Owner işlemleri mobil API'yi de kullanabilir; web tarafı aynı Application katmanını çağırır.

Kapsam:
1) "Eklentiler" sayfası:
   - Katalog kartları: ad, açıklama, aylık/yıllık fiyat, kota, "Planında var" / "Satın al" / "Yönet".
   - Satın alma modalı: dönem (aylık/yıllık), adet (metered ise), toplam net/KDV/dahil, onay.
   - Aktif eklentiler: başlangıç/bitiş, durum, "Dönem sonunda iptal" / "İptali geri al", kota çubuğu.
2) "Özellikler" sayfası:
   - İşletmenin tüm özellikleri; core kilitli, opsiyonel switch.
   - Kapatınca: "Bu özellik kapatılsın mı? Faturalama etkilenmez." uyarısı.
   - Hakkı olmayan özellik: kilit + "Satın al" CTA.
3) "Kullanım" sayfası: SMS/WhatsApp kredisi, dönem, kalan, aşım uyarısı (%80).
4) "Faturalar": dönem, plan satırı, add-on satırları, KDV, toplam, iade.
5) Dashboard'a "Eklenti geliri/kullanım" kartı (owner'ın kendi kullanımı).
6) Yetki: yalnız işletme sahibi satın alır/iptal eder; çalışan yalnız görür.
7) Boş/limit/hata durumları: feature off, kota bitti, ödeme simülasyonu başarısız.
8) Testler: satın alma, iptal, toggle, kota, yetki.

Kabul kriterleri:
- Owner, kod müdahalesi olmadan eklenti alıp kapatabilir.
- Faturalama ile operasyonel aç/kapat birbirinden ayrı görünür.
~~~

---

### P1 — Mesajlaşma & teyit (SMS / WhatsApp) — premium add-on

~~~text
Hedef: Randevu hatırlatma ve teyidini SMS/WhatsApp ile yapmak. Platform tahsilat yapmaz; yalnız işletmeden add-on ücreti alınır.

Kapsam:
1) Kanal soyutlaması: IMessageSender (Email, Push, Sms, WhatsApp). Mevcut Email/Push servislerini bozmadan adapter ekle.
   - Sağlayıcı: Netgsm/İletimerkezi (SMS), WhatsApp Cloud API (şablon mesaj).
   - Development/Test: konsol/log simülasyonu; dış çağrı yok.
2) Consent:
   - ConsentChannel Sms/WhatsApp kaydı yoksa gönderim yok; opt-out (STOP) işlenir.
   - Misafir müşteride telefon zorunlu; consent işletme tarafından alınmış varsayılır, kayıt altına alınır.
3) Şablonlar:
   - Reminder (24s), ConfirmationRequest, Confirmed, Cancelled, Rescheduled, NoShowFollowUp, ReviewRequest.
   - Türkçe varsayılan + değişkenler (ad, işletme, hizmet, tarih, personel).
   - İşletme bazında şablon düzenleme (premium).
4) Feature gate + kota:
   - SMS_REMINDER / WHATSAPP_REMINDER kapalıysa hiç mesaj gitmez.
   - Her gönderim 1 kredi; kota yoksa 409 ve job başarısız sayılmaz (retry yok).
5) Teyit akışı (ücretsiz CONFIRMATION_BASIC + premium kanal):
   - Randevu oluşunca teyit isteği (push/e-posta ücretsiz; SMS/WhatsApp premium).
   - Link: /confirm/{token} ve /cancel/{token}; token tek kullanımlık, TTL 48s.
   - Teyit edilmezse 24s önce hatırlatma; işletme ayarıyla "teyitsiz randevuyu otomatik iptal" opsiyonu.
6) Job:
   - Mevcut AppointmentWorkflowBackgroundService'i genişlet; işletme bazında feature kontrolü.
   - Mesaj kaydı: MessageLog (BusinessId, AppointmentId, Channel, To, Template, Status, ProviderId, Error, SentAt, Cost).
7) API:
   - GET/PUT /api/messaging/settings
   - GET/POST /api/messaging/templates
   - POST /api/messaging/test-send (limitli)
   - POST /api/appointments/{id}/confirm (public token)
   - POST /api/appointments/{id}/decline (public token)
8) Back office: kanal ayarları, şablon editörü, gönderim logu, kredi kullanımı.
9) Testler: consent yok, feature off, kota, şablon değişkenleri, token expiry, double confirm, opt-out.

Kabul kriterleri:
- Misafir randevuda telefonla hatırlatma/teyit çalışır.
- Hiçbir koşulda müşteriden ücret/ödeme istenmez.
- Feature kapalıyken mesaj üretilmez.
~~~

---

### P2 — Bekleme listesi otomasyonu — premium add-on

~~~text
Hedef: İptal/erteleme olunca boş slotu otomatik doldurmak (tahsilatsız).

Kapsam:
1) Olay tetikleyicileri: appointment cancel, reschedule, no-show, employee time-off, business closure.
   → BusinessId + ServiceId + SlotStart için uygun WaitlistEntry'leri bul.
2) Otomatik teklif:
   - FIFO + opsiyonel öncelik: en yakın geçmiş randevu, paket sahibi, yüksek güvenilirlik skoru.
   - Aynı slot için çift teklif yok; max N aday (ayar).
   - Offer TTL (mevcut WaitlistPolicy) + kaskad: süre dolunca sıradaki adaya.
3) Worker: WaitlistOfferExpiryBackgroundService (5 dk).
   - Süresi dolan Pending → Expired; sıradaki adaya teklif.
   - Kabul edilen → Appointment oluştur (çakışma kontrolü + idempotency).
4) Feature gate: WAITLIST_AUTOMATION yoksa yalnız manuel akış (mevcut CreateWaitlistOffers) çalışır.
5) Bildirim: kanal entitlement'a göre push/e-posta/SMS/WhatsApp.
6) API:
   - POST /api/waitlist/entries (mevcut)
   - GET /api/waitlist/entries?businessId=&status=
   - POST /api/waitlist/offers/{id}/accept (mevcut)
   - POST /api/waitlist/offers/{id}/decline
   - GET /api/waitlist/offers?businessId=
   - PUT /api/waitlist/settings {autoOffer, maxCandidates, offerTtlMinutes, priorityRule}
7) Back office: kuyruk ekranı (sıra, tercih, teklif durumu, sonuç), otomasyon ayarları, doluluk kazanım raporu.
8) Testler: iptal→teklif, TTL→kaskad, kabul→randevu, çakışma, feature off, çift teklif.

Kabul kriterleri:
- İptal sonrası slot, insan müdahalesi olmadan adaya teklif edilir.
- Süre dolunca otomatik sıradaki adaya geçer.
~~~

---

### P3 — Gelişmiş analitik ve öngörü — premium add-on

~~~text
Hedef: Atıl kapasiteyi ölçen ve yöneten raporlar.

Kapsam:
1) Metrikler:
   - Doluluk: gün/saat/çalışan/hizmet bazında; kapasite = çalışma saati × personel (kaynak varsa kaynak).
   - No-show ve iptal oranı (trend, kanal, müşteri segmenti).
   - RevPASH / randevu başına gelir (Sale modülü varsa; yoksa hizmet fiyatı snapshot'ı).
   - Boş slot heatmap (7/30 gün, saat bazında).
   - Kanal ROI (kampanya attribution), yeni/tekrar müşteri oranı.
   - Bekleme listesi kazanımı, teyit oranı, hatırlatma etkisi.
2) API:
   - GET /api/reports/occupancy?businessId=&from=&to=&groupBy=day|hour|employee|service
   - GET /api/reports/no-show?...
   - GET /api/reports/revenue?...
   - GET /api/reports/heatmap?...
   - GET /api/reports/channels?...
   - GET /api/reports/forecast?days=14 (basit hareketli ortalama; ML yok)
3) Performans: aggregate SQL/view; 30 gün için <1s; sayfalama yok, özet döner.
4) Feature gate: ADVANCED_REPORTING; kapalıysa temel dashboard kalır.
5) Back office: rapor sayfası (filtre, grafik, CSV export), owner dashboard'a kartlar.
6) Testler: hesaplama doğruluğu (sabit veri), saat dilimi, feature off, yetki.

Kabul kriterleri:
- İşletme "hangi gün/saat boş" ve "no-show ne kadar" sorularını tek ekranda görür.
- Rapor, feature kapalıyken 403 döner; temel dashboard bozulmaz.
~~~

---

### P4 — Dinamik fiyat & last-minute teşvik — premium add-on (tahsilatsız)

~~~text
Hedef: Boş slotu indirimle doldurmak. Müşteriden ödeme alınmaz; yalnız randevu fiyatı gösterimi/indirim uygulanır.

Kapsam:
1) Fiyat snapshot: Appointment'a PriceSnapshot alanları ekle (ServicePrice, DiscountAmount, FinalPrice, Currency, PriceRuleId?).
   - Mevcut randevular için service fiyatından backfill; fiyat yoksa null.
2) Fiyat kuralları (PriceRule):
   - BusinessId, ServiceId?, EmployeeId?, DayOfWeek?, TimeFrom/To, LeadTimeMin/Max, DiscountType (Percent/Fixed), DiscountValue, MaxUses?, ValidFrom/To, IsActive, Priority.
   - Örnek: "bugün 3 saat içindeki boş slotlarda %20".
3) Uygulama:
   - Randevu oluştururken kural motoru en yüksek öncelikli uygun kuralı seçer; fiyat snapshot'ı yazar.
   - Public/mobil fiyat gösterimi: liste fiyatı + indirim + final.
4) API:
   - GET/POST/PUT/DELETE /api/pricing/rules
   - GET /api/pricing/quote?businessId=&serviceId=&employeeId=&date= (opsiyonel)
   - Randevu DTO'larına price alanları.
5) Back office: kural listesi, önizleme, aktif/pasif, çakışma uyarısı.
6) Feature gate: DYNAMIC_PRICING.
7) Testler: kural önceliği, lead time, snapshot değişmezliği, indirim %100 sınırı, feature off.

Kabul kriterleri:
- Last-minute boş slot indirimli fiyatla gösterilir.
- Geçmiş randevunun fiyatı hizmet fiyatı değişse de değişmez.
- Hiçbir ödeme/tahsilat akışı yoktur.
~~~

---

### P5 — Tekrarlayan randevu & otomatik rebooking — premium add-on

~~~text
Hedef: Düzenli müşteri (berber/kuaför) için seri randevu ve otomatik yeniden planlama.

Kapsam:
1) RecurringAppointmentSeries:
   - BusinessId, UserId?/Guest bilgileri, ServiceId, EmployeeId, Frequency (Weekly/BiWeekly/Monthly), Interval, Occurrences?, UntilDate?, Status (Active/Paused/Cancelled), CreatedBy.
   - Üretim: ilk N randevu (max 12) oluşturulur; çakışanlar atlanır + raporlanır.
2) Otomatik rebooking:
   - Randevu Completed olunca "X hafta sonra aynı saat" önerisi (push/e-posta/SMS).
   - Tek tıkla kabul linki; süre dolunca expire.
   - İşletme ayarı: otomatik oluştur / yalnız öner.
3) Reengagement entegrasyonu:
   - REENGAGEMENT_AUTOMATION açıksa aday listesi otomatik kampanyaya dönüşür (mevcut CreateCampaign/RecordSpend).
   - Consent ve kota kontrolü.
4) API:
   - POST/GET/PUT/DELETE /api/recurring-series
   - POST /api/recurring-series/{id}/pause|resume|cancel
   - POST /api/appointments/{id}/rebook-proposal
   - GET /api/reengagement/suggestions (mevcut candidates + gönderim durumu)
5) Back office: seri listesi, takvimde seri rozeti, duraklat/iptal, rebooking ayarları.
6) Feature gate: RECURRING_APPOINTMENTS (+ REENGAGEMENT_AUTOMATION ayrı).
7) Testler: seri üretimi, çakışma atlama, completed→öneri, consent yok, feature off.

Kabul kriterleri:
- Seri randevular tek işlemle oluşur; çakışanlar randevu yaratmaz.
- Tamamlanan randevu sonrası otomatik geri kazanım akışı çalışır.
~~~

---

### P6 — Kaynak/oda/koltuk kapasitesi, grup ve walk-in — premium add-on'lar

~~~text
Hedef: Kapasiteyi yalnız çalışanla değil, fiziksel kaynakla modellemek; anlık kuyruk eklemek.

Kapsam:
1) Resource entity: BusinessId, Name, Type (Room/Chair/Equipment), Capacity, IsActive.
   - ServiceResource (ServiceId, ResourceId, Quantity), EmployeeResource? opsiyonel.
   - AppointmentResource (AppointmentId, ResourceId, Quantity).
2) Çakışma: mevcut BookingGuard'a kaynak boyutu ekle; aynı kaynakta overlap engeli.
3) Group booking: Service.GroupCapacity; aynı slotta N kişi; Appointment.GroupSize.
   - Müşteri tarafı: "2 kişi" seçimi; fiyat × kişi (snapshot).
4) Walk-in queue:
   - WalkInEntry (BusinessId, Name, Phone?, ServiceId?, EmployeeId?, Status, JoinedAt, CalledAt, CompletedAt).
   - "Şu an müsait" önerisi; sıra ekranı; ortalama bekleme.
5) API:
   - GET/POST/PUT/DELETE /api/resources
   - GET /api/resources/availability?date=
   - POST /api/walkin/entries, POST /api/walkin/{id}/call|complete|cancel, GET /api/walkin/queue
   - Randevu DTO'larına resourceIds + groupSize.
6) Back office: kaynak tanımı, günlük kaynak takvimi, walk-in kuyruğu, grup randevu rozeti.
7) Feature gate: RESOURCE_CAPACITY / GROUP_BOOKINGS / WALKIN_QUEUE ayrı ayrı.
8) Testler: kaynak çakışması, kapasite, grup fiyatı, walk-in sırası, feature off.

Kabul kriterleri:
- Oda/koltuk olmadan randevu, kaynak tanımlıysa kaynak atanmadan oluşmaz.
- Grup randevusu kapasiteyi doğru düşürür.
~~~

---

### P7 — No-show riski ve güvenilirlik (CORE, ücretsiz, tahsilatsız)

~~~text
Hedef: Kapora/ceza olmadan no-show'u azaltmak. Bu özellik ücretsizdir ve kapatılamaz.

Kapsam:
1) Müşteri güvenilirlik skoru (0-100):
   - Geçmiş no-show, geç iptal, tamamlanan randevu, teyit oranı.
   - Misafirde telefon doğrulaması yoksa risk yükselir (yalnız bilgi).
   - Skor randevu oluşturmada engel değil; işletme görür, politika uygular.
2) Teyit akışı: CONFIRMATION_BASIC (push/e-posta ücretsiz).
   - 48s/24s teyit isteği; teyit edilmezse işletmeye uyarı.
3) İşletme politikası (bilgilendirme):
   - "24 saat içinde iptal etmeyin" metni; randevu onay ekranında gösterilir.
   - Ceza/ücret YOK; yalnız bilgilendirme ve kara liste.
4) Kara liste otomasyonu:
   - Mevcut 3 aktif randevu kuralı korunur.
   - İşletme ayarı: X no-show sonrası otomatik kara liste (manuel onay opsiyonel).
5) API:
   - GET /api/customers/{userId}/reliability?businessId=
   - GET /api/customers/lookup?phone= (misafir geçmişi)
   - PUT /api/businesses/{id}/appointment-policy (metin + noShowThreshold)
6) Back office: müşteri kartında güvenilirlik, randevu detayında risk rozeti, politika ayarı.
7) Testler: skor hesaplama, teyit akışı, kara liste eşiği, feature core (kapatılamaz).

Kabul kriterleri:
- Hiçbir müşteriden ücret/ceza alınmaz.
- Risk bilgisi işletmeye görünür, randevu engellenmez (kara liste hariç).
~~~

---

### P8 — Keşif, yorum yanıtı, referral (core + premium)

~~~text
Hedef: Talep üretimini güçlendirmek.

Kapsam:
1) Keşif iyileştirme (CORE):
   - Arama sıralaması: rating + mesafe + "bugün müsait" + fiyat aralığı + hizmet.
   - GET /api/businesses/search → yeni filtreler: availableToday, lat/lng/radius, minRating, priceRange, serviceId.
   - Public page: "en yakın müsait saat" gösterimi.
2) Sponsorlu sıralama (premium, ayrı add-on `DISCOVERY_BOOST` ileride):
   - Bu fazda yalnız altyapı: Business.IsFeatured, FeaturedUntil; admin yönetir.
3) Yorum yanıtı (premium `REVIEW_REPLY`):
   - ReviewReply entity (ReviewId, BusinessId, Text, CreatedBy, CreatedAt, UpdatedAt).
   - POST/PUT/DELETE /api/reviews/{id}/reply; public sayfada yanıt.
4) Referral (core, ileride premium):
   - Davet kodu, davet eden/edilen, ödül tanımı (ücretsiz ay / kredi).
   - MVP: yalnız kayıt + rapor; ödül otomasyonu sonraki faz.
5) Back office: featured işletme yönetimi, yorum yanıt moderasyonu, referral raporu.
6) Testler: sıralama filtreleri, yanıt yetkisi, feature off, public görünürlük.

Kabul kriterleri:
- "Bugün müsait" filtresi doğru çalışır.
- Yorum yanıtı yalnız işletme sahibi tarafından yazılır.
~~~

---

### P9 — İç finans otomasyonu (opsiyonel premium; platform tahsilatı DEĞİL)

~~~text
Hedef: İşletmenin kendi iç muhasebesini randevuyla ilişkilendirmek. Platform müşteriden para almaz; yalnız işletme aboneliği faturalanır.

Kapsam:
1) Randevu tamamlanınca taslak Sale oluştur (opsiyonel ayar):
   - Sale.AppointmentId, SaleLine = hizmet + fiyat snapshot; Payment işletme tarafından girilir.
   - Otomatik tamamlama yok; işletme onaylar.
2) Komisyon otomasyonu:
   - Completion'da CommissionAccrual (employee, service, amount, period) oluştur; mevcut Commission modülünü kullan.
3) Rapor: personel hakediş, hizmet kârlılığı, günlük kapanış.
4) Feature gate: CASH_MANAGEMENT / COMMISSION_MANAGEMENT / SERVICE_PACKAGES.
5) API: mevcut Sale/Cash/Commission endpoint'leri + appointmentId filtresi.
6) Back office: randevu detayında "satışa dönüştür", komisyon dökümü.
7) Testler: taslak satış, çift satış engeli, komisyon, feature off.

Kabul kriterleri:
- Platform adına hiçbir tahsilat/escrow yoktur.
- İşletme kendi satışını randevuya bağlayabilir.
~~~

---

### P10 — API sertleştirme, sürümleme, dokümantasyon

~~~text
Kapsam:
1) Tüm yeni endpoint'ler için API versioning stratejisi (mevcut route'lara dokunmadan /api/v2 veya header).
2) Idempotency: POST add-on purchase, waitlist accept, recurring create için Idempotency-Key desteği.
3) Rate limit: messaging test-send, public confirm/cancel, search.
4) Audit: entitlement değişiklikleri, add-on satın alma/iptal, override.
5) Swagger: örnek istek/yanıt, hata kodları, feature gate açıklamaları.
6) Health/metrics: feature gate reddi sayacı, kota tüketimi, mesaj başarı oranı.
7) Test: sözleşme testleri (DTO alan adları), 403/409 senaryoları.

Kabul kriterleri:
- Mobil tek dokümandan tüm yeni akışları uygulayabilir.
- Kırıcı değişiklik yok; eski endpoint'ler çalışır.
~~~

---

## 3. MOBİL UYGULAMA PROMPTLARI (C0–C9)

> Varsayım: API-first mobil uygulama; framework ne olursa olsun aynı sözleşme geçerli. Tüm ekranlar feature flag’e göre koşullu render edilir.

### C0 — Bootstrap, entitlement store ve feature-off davranışı

~~~text
Hedef: Uygulama açılışında işletmenin tüm yetkilerini tek yerden yüklemek.

Yap:
1) Login sonrası `GET /api/features` + `GET /api/features/catalog` + `GET /api/Subscription/me` paralel çağır.
2) Merkezi `entitlements` store: code → {isEnabled, source, canDisable, quota, addOn}.
3) Global `FeatureGate` bileşeni/guard: kapalı özellik ekranı açılırsa upsell sayfasına yönlendir; menüde kilitle.
4) 403 `FEATURE_NOT_ENABLED` ve 409 `FEATURE_QUOTA_EXCEEDED` için ortak hata işleyici:
   - Upsell modalı (fiyat + "Satın al")
   - Kota bitti modalı (kalan 0, yenileme tarihi, "Kredi yükle")
5) Offline/cache: son entitlement cache’lenir; süre 5 dk; kritik işlem öncesi tazele.
6) Analytics: `feature_view`, `feature_gate_hit`, `upsell_shown`, `upsell_purchase_clicked`.

Kabul: Feature kapalıyken ilgili ekran veri çağırmaz; menüde kilit görünür.
~~~

### C1 — Eklenti mağazası ve yönetimi

~~~text
Ekranlar:
1) "Eklentiler" listesi: kategori sekmeleri; kartta ad, açıklama, aylık/yıllık fiyat, kota, durum rozeti (Planında / Aktif / Satın al / İptal planlandı).
2) Detay: fayda maddeleri, fiyat karşılaştırma (aylık vs yıllık %20 avantaj), kota, SSS.
3) Satın alma akışı: dönem seçimi, adet (metered), özet (net/KDV/toplam), onay, başarı/hata.
4) Aktif eklenti yönetimi: "İptal et" (dönem sonunda), "İptali geri al", kullanım çubuğu.
5) Özellikler ekranı: switch (core disabled), kapatma onayı "Faturalama etkilenmez".
6) Ödeme: mevcut abonelik ödeme akışını kullan; müşteriden ödeme alma ekranı YOK.

API: P0-2/P0-3 endpoint'leri. Hata: ADDON_ALREADY_ACTIVE, FEATURE_CORE_IMMUTABLE, PLAN_CHANGE_BLOCKED.
Kabul: Satın alma sonrası entitlement store anında güncellenir.
~~~

### C2 — Bekleme listesi ve otomatik teklifler

~~~text
Ekranlar:
1) Kuyruk: sıra, müşteri, tercih (gün/saat/personel), durum, teklif geçerlilik sayacı.
2) Teklifler: Pending/Accepted/Expired; "Sıradaki adaya geç" (manuel), "Otomasyonu aç/kapat".
3) Ayarlar: otomatik teklif, max aday, TTL, öncelik kuralı.
4) Boş slot kartında "Bekleme listesine teklif et" aksiyonu.
5) Push deep link: teklif → kabul/red.

Feature gate: WAITLIST_AUTOMATION. Kapalıysa yalnız manuel teklif.
Kabul: Sayaç doğru; süre dolunca liste yenilenir; kabul sonrası randevu detayına gider.
~~~

### C3 — Mesajlaşma, şablonlar ve teyit

~~~text
Ekranlar:
1) Kanallar: SMS / WhatsApp / E-posta / Push; durum, kredi, fiyat, "Aç".
2) Şablonlar: reminder, confirmation, cancellation, reschedule, review; değişkenler; önizleme; test gönder.
3) Teyit ayarları: kaç saat önce, kaç kez, teyitsizse ne olsun (bilgilendir / otomatik iptal).
4) Gönderim logu: randevu, kanal, durum, hata, maliyet.
5) Randevu detayında "Teyit durumu" rozeti ve "Tekrar gönder".

Feature gate: SMS_REMINDER / WHATSAPP_REMINDER. Consent yoksa uyarı.
Kabul: Test gönder limiti; kota bitince net mesaj; opt-out görünür.
~~~

### C4 — Analitik ekranları

~~~text
Ekranlar:
1) Doluluk: gün/saat/çalışan/hizmet; tarih aralığı; trend çizgisi.
2) Heatmap: 7/30 gün × saat; boş slot vurgusu.
3) No-show/iptal: oran, trend, kanal kırılımı.
4) Gelir: randevu başına, RevPASH (varsa), hizmet/personel kırılımı.
5) Kanal ROI: kampanya, harcama, randevu, gelir.
6) CSV export / paylaş.

Feature gate: ADVANCED_REPORTING. Kapalıysa temel dashboard.
Kabul: Filtre değişince tekrar fetch; boş veri durumu; saat dilimi doğru.
~~~

### C5 — Dinamik fiyat kuralları

~~~text
Ekranlar:
1) Kural listesi: ad, kapsam (hizmet/personel/gün/saat), indirim, geçerlilik, aktif.
2) Yeni kural sihirbazı: koşul → indirim → önizleme (örnek randevu fiyatı) → kaydet.
3) Çakışma uyarısı: aynı kapsamda öncelik.
4) Randevu oluşturma ekranında fiyat özeti: liste, indirim, final.

Feature gate: DYNAMIC_PRICING. Tahsilat/ödeme ekranı YOK.
Kabul: Kural kapsamı dışında indirim uygulanmaz; önizleme doğru.
~~~

### C6 — Tekrarlayan randevu ve rebooking

~~~text
Ekranlar:
1) "Seri oluştur": müşteri, hizmet, personel, sıklık, başlangıç, bitiş/tekrar sayısı; çakışanları önizle.
2) Seri listesi: durum, sonraki randevu, duraklat/iptal.
3) Randevu tamamlandığında "X hafta sonra aynı saat" kartı; kabul/red.
4) Reengagement önerileri: müşteri, son randevu, önerilen aksiyon, gönderim durumu.

Feature gate: RECURRING_APPOINTMENTS / REENGAGEMENT_AUTOMATION.
Kabul: Çakışan seri randevusu oluşturmaz; kullanıcıya atlananlar raporlanır.
~~~

### C7 — Kaynak, grup ve walk-in

~~~text
Ekranlar:
1) Kaynaklar: oda/koltuk/ekipman CRUD, kapasite, hizmet eşleme.
2) Günlük kaynak takvimi: dolu/boş; randevuya kaynak atama.
3) Grup randevusu: kişi sayısı, kişi başı fiyat, toplam.
4) Walk-in kuyruğu: ekle, sıra, "geldi/çağır/tamamla/iptal", tahmini bekleme.
5) Randevu kartında kaynak ve grup rozeti.

Feature gate: RESOURCE_CAPACITY / GROUP_BOOKINGS / WALKIN_QUEUE.
Kabul: Kaynak kapasitesi aşılamaz; walk-in sırası anlık güncellenir.
~~~

### C8 — Müşteri güvenilirliği ve no-show (core)

~~~text
Ekranlar:
1) Randevu detayında risk rozeti (düşük/orta/yüksek) + gerekçe.
2) Müşteri kartında geçmiş: tamamlanan, no-show, geç iptal, teyit oranı.
3) İşletme politikası metni ve no-show eşiği ayarı.
4) Kara listeye ekle/çıkar (mevcut akış) + "otomatik ekle" anahtarı.
5) Teyit durumu ve "teyit iste" aksiyonu.

Not: Hiçbir ücret/ceza/tahsilat gösterilmez.
Kabul: Risk skoru bilgilendirici; randevu engellemez (kara liste hariç).
~~~

### C9 — Keşif, yorum yanıtı ve public sayfa

~~~text
Ekranlar:
1) Arama: "bugün müsait", mesafe, puan, fiyat, hizmet filtreleri; sıralama.
2) İşletme public sayfası: en yakın müsait saat, hizmetler, yorumlar + işletme yanıtı.
3) Yorum yanıtı: yaz/düzenle/sil (premium).
4) Paylaşım/deep link: işletme ve randevu.

Feature gate: REVIEW_REPLY (premium), keşif core.
Kabul: Filtre sonuçları doğru; yanıt yalnız sahibe görünür.
~~~

---

## 4. QA / ROLLOUT PROMPTLARI

### Q1 — Test ve kabul
~~~text
Her faz için:
1) Unit: handler happy path, yetki, feature off, kota, çapraz kiracı.
2) Integration: SQL Server fixture ile migration + seed + kritik akış (randevu, add-on satın alma, waitlist kabul).
3) Contract: mobil DTO alan adları, hata kodları.
4) Regression: mevcut 705+ test; randevu oluşturma (userId + guest) bozulmaz.
5) Manual smoke: Test ortamında işletme sahibi + çalışan + müşteri rolleri.
Kabul: build 0 hata, test 100% geçer, migration idempotent.
~~~

### Q2 — Kademeli yayın
~~~text
1) FeatureDefinition.IsActive = global kill switch.
2) Pilot: 5 işletme, her yeni add-on için override ile aç; 2 hafta metrik izle.
3) Metrikler: feature gate hit, upsell dönüşüm, add-on MRR, mesaj başarı oranı, no-show değişimi.
4) Geri alma: IsActive=false → tüm işletmelerde anında kapanır; veri silinmez.
5) Duyuru: işletme panelinde "Yeni" rozeti + fiyat.
Kabul: Feature kapatma veri kaybı yaratmaz; job'lar durur.
~~~

---

## 5. BULGU → PROMPT İZLENEBİLİRLİK

| Bulgu | Prompt |
|---|---|
| No-show koruması (tahsilatsız) | P7, C8, P1 |
| Bekleme listesi yarı manuel | P2, C2 |
| SMS/WhatsApp yok | P1, C3 |
| Dinamik fiyat yok | P4, C5 |
| Analitik zayıf | P3, C4 |
| Tekrar randevu yok | P5, C6 |
| Kaynak/oda/grup/walk-in yok | P6, C7 |
| Back office owner eksikleri | P0-4, P0-5 |
| Keşif/yorum yanıtı | P8, C9 |
| Plan/feature gating yok | P0-1, P0-2, P0-3 |
| API sertleştirme | P10 |
| Mobil tüketim | C0–C9 |

---

## 6. HER PROMPT İÇİN DEFINITION OF DONE

- [ ] Domain + migration + seed (idempotent)
- [ ] Application handler + validator + yetki + feature gate
- [ ] API endpoint + Swagger + hata kodları
- [ ] Back office ekranı (admin ve/veya owner)
- [ ] Audit kaydı
- [ ] Unit + integration testleri; mevcut testler geçer
- [ ] Feature kapalıyken tam davranış testi
- [ ] Kota/limit testi
- [ ] Çapraz kiracı testi
- [ ] Dokümantasyon: fiyat, kota, kullanım, geri alma

---

## 7. NOTLAR

- Fiyatlar ve kota değerleri **ürün kararı**; kodda sabit tutulmaz, back office’ten yönetilir. Yalnızca seed başlangıç değeri verir.
- Feature kodları mevcut `FeatureCodes` sabitlerine eklenir; mevcut kodlar değiştirilmez.
- `BusinessFeatureOverride` yalnız admin içindir; işletme sahibi `BusinessFeaturePreference` kullanır. İkisini karıştırma.
- Add-on satın alma, mevcut abonelik ödeme simülasyonunu kullanır; gerçek sağlayıcı entegrasyonu ayrı bir iştir.
- Mobil uygulama, feature kapalıyken **veri çağırmaz**; yalnız upsell gösterir.
- Hiçbir promptta müşteriden para alma, kapora, ceza, escrow, kart saklama akışı yoktur.
