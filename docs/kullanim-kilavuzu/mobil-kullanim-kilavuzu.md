# Rezervise Mobil — Kullanım Kılavuzu

> Bu kılavuz, Rezervise mobil uygulamasının (ve mobil API'nin arkasındaki iş mantığının) son kullanıcı perspektifinden açıklamasıdır. Kullanıcılar üç rolden birindedir: **Müşteri**, **İşletme Sahibi** ve **Çalışan**. Kılavuz; randevu, takvim, bekleme listesi, paket, kasa, satış, stok, komisyon, abonelik, eklenti (add-on), mesajlaşma, raporlama ve otomasyon akışlarını kapsar.

---

## İçindekiler

1. [Roller ve yetkiler](#1-roller-ve-yetkiler)
2. [Özellik ve hak (entitlement) sistemi](#2-özellik-ve-hak-entitlement-sistemi)
3. [Müşteri yolculuğu](#3-müşteri-yolculuğu)
4. [İşletme sahibi: ilk kurulum](#4-işletme-sahibi-ilk-kurulum)
5. [Takvim, çalışma saatleri, izin ve kapanış](#5-takvim-çalışma-saatleri-izin-ve-kapanış)
6. [Randevu yönetimi](#6-randevu-yönetimi)
7. [Bekleme listesi](#7-bekleme-listesi)
8. [Hizmet paketleri](#8-hizmet-paketleri)
9. [Kasa, satış, stok ve komisyon](#9-kasa-satış-stok-ve-komisyon)
10. [Abonelik ve eklentiler](#10-abonelik-ve-eklentiler)
11. [Mesajlaşma, şablonlar ve teyit](#11-mesajlaşma-şablonlar-ve-teyit)
12. [Gelişmiş raporlar ve kapasite](#12-gelişmiş-raporlar-ve-kapasite)
13. [Tekrarlayan randevular ve yeniden rezervasyon](#13-tekrarlayan-randevular-ve-yeniden-rezervasyon)
14. [Kaynak, grup rezervasyonu ve walk-in kuyruğu](#14-kaynak-grup-rezervasyonu-ve-walk-in-kuyruğu)
15. [Dinamik fiyatlandırma](#15-dinamik-fiyatlandırma)
16. [Müşteri güvenilirliği, kara liste ve politika](#16-müşteri-güvenilirliği-kara-liste-ve-politika)
17. [Yorumlar ve yorum yanıtı](#17-yorumlar-ve-yorum-yanıtı)
18. [Referans (referral) ve keşif](#18-referans-referral-ve-keşif)
19. [Otomasyonlar ve arka plan işleri](#19-otomasyonlar-ve-arka-plan-işleri)
20. [Hata kodları sözlüğü](#20-hata-kodları-sözlüğü)

---

## 1. Roller ve yetkiler

| Rol | Kapsam | Tipik eylemler |
|---|---|---|
| **Müşteri** (Customer) | Kendi hesabı | Keşif, randevu alma/iptal/erteleme, teyit, değerlendirme, favori, bekleme listesine katılma, paket satın alma |
| **İşletme Sahibi** (BusinessOwner) | Sahip olduğu işletme(ler) | Her şey: kurulum, personel, hizmet, takvim, randevu, kasa, satış, abonelik, eklenti, rapor, politika |
| **Çalışan** (Employee) | Kendisine atanan izinler | İzin talebi, özel çalışma saati talebi, atanmışsa randevu onay/tamamla/no-show, kısıtlı kasa/satış |

Yetki her zaman **oturumdaki JWT kimliğinden** çözülür; istek gövdesindeki `userId`/`businessId` değerleri yetki kaynağı değildir. Bir işletmeye ait olmayan kişi o işletmenin verisine erişmeye çalışırsa **403 FORBIDDEN** alır.

Çalışanın hangi eylemleri yapabileceği, sahibinin atadığı **çalışan izin matrisi** ile belirlenir (ör. randevuları görme/onaylama, izin onaylama, kasa, satış, komisyon). Yetkisi olmayan bir eylem menüde gizlenir; API yine de reddeder.

---

## 2. Özellik ve hak (entitlement) sistemi

Rezervise'te her modül bir **özellik kodu** ile temsil edilir ve her işletme için ayrı ayrı açık/kapalı olabilir. Karar tek bir kaynaktan, şu **öncelik sırasıyla** verilir:

1. **Yönetici istisnası** (BusinessFeatureOverride) — en yüksek; platform yöneticisi belirli bir süre için açar/kapatır.
2. **Satın alınmış eklenti** (BusinessFeatureAddOn) — işletme add-on'u satın almış ve aktif.
3. **Plan içeriği** (PlanFeature) — işletmenin abone olduğu plan bu özelliği içeriyor.
4. **Çekirdek (Core) varsayılanı** — ücretsiz, her planda açık, kapatılamaz.
5. Aksi halde **kapalı**.

İşletme ayrıca hakkı olan **opsiyonel** bir özelliği kendi tercihiyle kapatabilir (BusinessFeaturePreference). Bu kapatma **faturalamayı durdurmaz** — yalnızca operasyonel kullanımı kapatır. Çekirdek özellikler kapatılamaz.

### 2.1 Çekirdek özellikler (ücretsiz, zorunlu, kapatılamaz)

| Kod | Kapsam |
|---|---|
| `APPOINTMENT_BASIC` | Randevu oluştur/iptal/ertele, uygunluk, çakışma, idempotency |
| `CALENDAR_BASIC` | Çalışma saatleri, izin, özel kapanış, mola |
| `STAFF_SERVICE_BASIC` | Personel, hizmet, personel-hizmet eşlemesi |
| `GUEST_CUSTOMER_BASIC` | Misafir müşteri (zorunlu telefon ile) |
| `NOTIFICATION_BASIC` | E-posta + push hatırlatma (24 saat önce) |
| `CONFIRMATION_BASIC` | Push/e-posta ile teyit isteme |
| `DASHBOARD_BASIC` | Günlük randevu/no-show/doluluk özeti |
| `BLACKLIST_BASIC` | İşletmenin kendi müşterisini engellemesi |
| `REVIEW_BASIC` | Yorum toplama, listeleme |
| `NO_SHOW_RISK_BASIC` | Risk skoru + politika bilgilendirmesi (tahsilatsız) |

### 2.2 Premium eklentiler (ücretli)

| Kod | Eklenti | Birim / Kota | Aylık net |
|---|---|---:|---:|
| `SMS_REMINDER` | SMS hatırlatma | 500 SMS/ay | ₺299 |
| `WHATSAPP_REMINDER` | WhatsApp hatırlatma | 1.000 mesaj/ay | ₺499 |
| `WAITLIST_AUTOMATION` | Bekleme listesi otomasyonu | — | ₺199 |
| `REENGAGEMENT_AUTOMATION` | Müşteri geri kazanımı | 1.000 mesaj/ay | ₺249 |
| `ADVANCED_REPORTING` | Gelişmiş raporlama | — | ₺299 |
| `DYNAMIC_PRICING` | Dinamik fiyat | — | ₺249 |
| `RECURRING_APPOINTMENTS` | Tekrarlayan randevu | — | ₺149 |
| `RESOURCE_CAPACITY` | Kaynak/oda/koltuk kapasitesi | — | ₺299 |
| `GROUP_BOOKINGS` | Grup rezervasyonu | — | ₺199 |
| `WALKIN_QUEUE` | Walk-in kuyruğu | — | ₺149 |
| `REVIEW_REPLY` | Yorum yanıtı | — | ₺99 |
| `MARKETING_ATTRIBUTION` | Kanal ROI | — | ₺199 |
| `SERVICE_PACKAGES` | Hizmet paketleri | — | ₺149 |
| `STOCK_MANAGEMENT` | Stok | — | ₺149 |
| `CASH_MANAGEMENT` | Kasa | — | ₺149 |
| `COMMISSION_MANAGEMENT` | Komisyon | — | ₺149 |
| `DATA_IMPORT` | Veri içe aktarma | — | ₺99 |

**Fiyat kuralları:** yıllık fiyat = aylık × 10; KDV oranı varsayılan %20'dir. Fiyatlar başlangıç değeridir ve platform yöneticisi tarafından değiştirilebilir. `Kurumsal` plan `ADVANCED_REPORTING`, `WAITLIST_AUTOMATION` ve `SMS_REMINDER` (500 kredi) içerir; `Başlangıç` planı yalnızca çekirdek özellikleri içerir.

> **Önemli sınır:** Platform, **yalnızca kendi üye işletmelerinden** plan ve eklenti ücreti alır. Müşteriden kapora, depozito, no-show cezası, randevu ücreti veya ödeme linki **asla** alınmaz. Kasa/satış modülleri işletmenin kendi iç muhasebesidir.

### 2.3 Deneme süresi ve paketler

- Etkin abonelikte her işletme, her özellik için **bir kez** deneme başlatabilir. Deneme süresi varsayılan 7 gündür (`Trials:<KOD>:Days` ile değiştirilebilir; 0 = kapalı). Kotalı özelliklerde deneme kredisi varsayılan 10'dur (1–100 arası).
- Deneme bitiminde **otomatik ücret alınmaz**.
- **Paketler (bundle):** altı sabit paket, içindeki satın alınabilir eklentilerin vergili fiyatları toplamıyla satılır; ek paket indirimi yoktur:
  - **Doluluk** (Waitlist + DynamicPricing + AdvancedReporting)
  - **İletişim** (SMS + WhatsApp)
  - **Müşteri sadakati** (Recurring + Reengagement + ReviewReply)
  - **Operasyon** (ResourceCapacity + GroupBookings + WalkInQueue)
  - **Finans** (Cash + Stock + Commission + ServicePackages)
  - **Tüm eklentiler**

---

## 3. Müşteri yolculuğu

### 3.1 Kayıt ve doğrulama

1. **Kayıt:** telefon numarası ile kayıt olunur. Ad/soyad 2–50 karakter, telefon ülke koduyla standart biçimde, parola 8–128 karakter (büyük/küçük harf + rakam + özel karakter). Müşteri için e-posta **opsiyonel**, işletme sahibi için **zorunludur**. Doğum tarihi verilirse 18 yaş denetimi uygulanır.
2. **Telefon doğrulama:** gönderilen OTP kodu girilir (baştaki sıfırlar korunur). Kod yeniden gönderilebilir.
3. **E-posta doğrulama (opsiyonel):** bağlantıdan alınan token ile tek yöntem seçilir.
4. **Giriş:** telefonla girişte de alan adı `email` kullanılır (telefon değeri bu alana yazılır). Doğrulanmamış telefonda ekrana dönülür.
5. **Oturum:** access + refresh token çifti güvenli depoda tutulur. 401 alınınca tek bir `refresh-token` çağrısı yapılır; eski token çifti tekrar kullanılmaz.

### 3.2 Keşif (işletme bulma)

- Konum: şehir → ilçe → mahalle → semt hiyerarşisi. Otomatik tamamlama (`Autocomplete`) en az 3 karakterle çalışır.
- Arama: işletme adı, kategori, hizmet odaklı arama, konum ve mesafe filtreleri.
- İşletme detayı: adres, telefon, e-posta, hizmetler, çalışanlar, puan ve "bugün müsait" bilgisi. Halka açık sayfada önümüzdeki 7 günün ilk uygun saati de gösterilir.

### 3.3 Randevu alma

1. İşletme → hizmet → çalışan → **müsait saatler** (`available-slots`) seçilir. Adım 15 dakika olabilir; süreyi hizmet süresi belirler. İzin, kapanış, mola ve çakışan randevular saatlerden elenir.
2. Randevu oluşturulurken istemci bir **Idempotency-Key** üretir ve saklar; aynı niyetin tekrarında aynı anahtar kullanılır (çift kayıt engellenir). Yanıt kaybolursa aynı anahtar ile tekrar denenir.
3. Randevu gövdesi: `userId` (randevu sahibi müşteri), `businessId`, `employeeId`, `serviceId`, `appointmentDate` (seçilen başlangıç saati, UTC), `notes` (en çok 500 karakter).
4. **Misafir randevu:** hesabı olmayan müşteri için işletme, **zorunlu telefon** ile misafir randevusu oluşturabilir (`GUEST_CUSTOMER_BASIC`).
5. Randevu sonrası **teyit isteği** gönderilir (ücretsiz push/e-posta; premium kanallar için bkz. Bölüm 11). Müşteri `confirm`/`decline` bağlantısıyla yanıtlar.

### 3.4 Müşteri eylemleri

| Eylem | Kural |
|---|---|
| İptal | Başlamadan önce; müşteri için eski başlangıca **en az 2 saat** kalmalı. `reason` en çok 500 karakter. |
| Erteleme | Yeni müsaitlik seçildikten sonra; yeni durum Pending olur, yeniden teyit istenebilir. |
| Değerlendirme | Yalnızca kendi **tamamlanmış** randevusu için. Puan 1–5, yorum 10–500 karakter. |
| Favori | İşletmeyi favorilere ekle/çıkar. |

### 3.5 Müşteri listeleri

- **Randevularım:** `Appointments/user/{userId}` — kendi randevuları, sayfalı.
- **Geçmiş:** `AppointmentHistory/appointment/{id}` ile tek randevunun durum geçmişi.
- **Bildirimler:** gelen kutusu, okunmamışlar, okundu işaretleme.
- **Favoriler:** favori işletmeler.

---

## 4. İşletme sahibi: ilk kurulum

1. **İşletme oluşturma:** ad, işletme türü, adres (şehir/ilçe/mahalle/semt), telefon ve e-posta (`{"value":"..."}`), haftalık çalışma saatleri, `planId` (kurulum deneme aboneliği başlatabilir). Sahip kimliği sunucudan gelir.
2. **Onay:** işletme platform yöneticisi tarafından onaylanana kadar görünür/rezerve edilebilir olmayabilir.
3. **Çalışan:** işletme oluşturulunca sahibin kendisi bir çalışan kaydı olarak da eklenir.
4. **Hizmetler:** `POST Service` ile hizmet eklenir — ad 2–100 karakter, süre 5–480 dakika ve beşin katı, para birimi ör. TRY. Fiyat verilirse pozitif olmalı (opsiyoneldir).
5. **Çalışanlar:** ad, soyad, telefon, isteğe bağlı çalışma saatleri. `createAccount=true` ise hesap e-postası ve parola ile çalışan hesabı açılır.
6. **Hizmet-çalışan eşlemesi:** iki yön vardır ve farklı davranır (bkz. aşağıdaki tablo).

### Hizmet-çalışan eşleme kuralları

| Amaç | İşlem |
|---|---|
| Hizmete çalışan ekle | `Service/{serviceId}/employees` — `{"employeeIds":[...]}` mevcutları korur |
| Tek ilişki kaldır | `DELETE Service/{serviceId}/employees/{employeeId}` (çalışanı kadrodan silmez) |
| Çalışanın tüm hizmetlerini düzenle | `PUT employees/{employeeId}/services` — `{"serviceIds":[...]}` **tam listeyi değiştirir**, boş dizi tüm atamaları kaldırır |

---

## 5. Takvim, çalışma saatleri, izin ve kapanış

| Katman | Akış |
|---|---|
| İşletme haftası | Haftalık çalışma günleri ve saatleri; gün kapatma/açma; silme |
| Çalışan haftası | Çalışanın kendi haftalık saatleri; açık günlerde başlangıç/bitiş ve en fazla iki mola |
| İzin (çalışan) | Talep oluştur → sahip onayla/reddet → çalışan iptal edebilir. İzin durumları ayrı enum: iptal/ret |
| Özel çalışma saati (çalışan) | Belirli bir tarih için özel saat talebi → sahip onayla/reddet (ret gerekçesiyle) |
| İşletme kapanışı | Tarih aralığı, tam gün veya kısmi (başlangıç/bitiş saatleriyle) |

Müsaitlik hesaplanırken sırayla şunlar gözetilir: işletme kapanışları → haftalık kapalı gün → onaylı izinler → çalışanın o tarihteki özel saati → normal çalışan haftası → işletme saatleri → molalar ve hizmet süresi.

---

## 6. Randevu yönetimi

### Durum akışı

```
Pending → Confirmed → Completed
   │          │
   ├──────────┴── NoShow
   └───────────── Cancelled
```

### Eylemler ve yetkiler

| Eylem | Kim | Koşul | Sonuç |
|---|---|---|---|
| `confirm` | Sahip/yönetici | Pending | Confirmed |
| `complete` | Sahip/yönetici | Confirmed ve başlangıç gelmiş | Completed |
| `cancel` | Pending/Confirmed | Başlamadan önce | Cancelled |
| `reschedule` | Pending/Confirmed | Yeni müsaitlik alındıktan sonra | Pending |
| `no-show` | Sahip veya atanmış çalışan | Başlangıçtan sonra Pending/Confirmed | NoShow |

- Completed/Cancelled/NoShow üzerinde yeni eylem sunulmaz.
- Müşterinin iptal/ertelemesi için eski başlangıca en az 2 saat kalmalıdır (sahip/atanmış çalışan için bu istisna diğer rollere yayılmaz).
- İşletme aktif ve onaylı, çalışan işletmeyle ve hizmetle ilişkili olmalıdır.

### Kara liste ve çakışma koruması

- Aynı işletmede 2 aktif gelecek randevusu olan müşterinin yeni girişimi kara liste kuralını tetikleyebilir (bkz. Bölüm 16).
- Aynı slotta iki müşteri: çakışmada saat kaldırılır, kullanıcı yeniden seçim yapar.

### Randevu sonrası otomasyonlar (Bölüm 19'da detay)

- **Tamamlanınca:** opsiyonel olarak taslak satış oluşturma (`CASH_MANAGEMENT`) ve komisyon tahakkuku (`COMMISSION_MANAGEMENT`).
- **No-show olunca:** opsiyonel otomatik kara liste ve boşalan slotun bekleme listesine sunulması.
- **İptal olunca:** dinamik fiyat kuralının limitinin geri verilmesi ve boşalan slotun değerlendirilmesi.

---

## 7. Bekleme listesi

Müşteri dolu bir güne kayıt olmak istediğinde bekleme listesine katılır.

1. **Katılım:** `Waitlist/join` — işletme, müşteri, hizmet, en erken tarih, varsa son tarih/çalışan tercihi. Dönen `entryId` iptal için saklanır.
2. **Manuel teklif:** boşluk açılınca yetkili kişi `Waitlist/offers` ile adaylara teklif üretir (`maxOffers` pozitif). Teklif süresi varsayılan 10 dakikadır.
3. **Kabul:** müşteri `Waitlist/accept` ile teklifi kabul eder. **Kabul tek başına randevu oluşturmaz** — müsaitlik yeniden kontrol edilip randevu oluşturma akışı tamamlanır.

### Otomasyon (premium `WAITLIST_AUTOMATION`)

- İptal/erteleme/no-show/izin/kapanış bir **boş pencere** oluşturur.
- Ayar: `autoOffer` (otomatik teklif), `maxCandidates` (1–50), `offerTtlMinutes` (1–1440), `priorityRule`.
- **Öncelik kuralları:** `FIFO` (başvuru sırası), `Recent` (son tamamlanan ziyaret), `Package` (aktif paket sahibi), `Reliability` (en yüksek güvenilirlik skoru). Eşitlikte başvuru sırası kullanılır.
- Süresi dolan teklif `Pending → Expired` olur ve sıradaki adaya yeni teklif üretilir (5 dakikalık tarama).
- Aynı slot için çift teklif oluşturulmaz.
- Otomasyon kapalıyken **manuel akış** çalışmaya devam eder.

---

## 8. Hizmet paketleri

Müşteri, birden fazla seansı indirimli satın alabilir (`SERVICE_PACKAGES`).

1. Paket tanımı oluştur → `servicePackageId`.
2. Müşteri satın alır → `customerPackageId` (tanım ve satın alınan hak farklı kimliklerdir).
3. Bakiye: `Package/{customerPackageId}/balance`.
4. **Rezervasyon:** Pending/Confirmed randevuya `Package/reserve` (customerPackageId, serviceId, appointmentId).
5. **Tüketim:** Completed sonrası `Package/consume` (aynı alanlar).
6. **Serbest bırakma:** `Package/release` (appointmentId).

Her işlemde bakiye yenilenir; başarılı bir işlem ikinci kez çalıştırılmaz.

---

## 9. Kasa, satış, stok ve komisyon

Bu modüller işletmenin **kendi iç muhasebesidir**; platform müşteriden para çekmez.

| Modül | Akış |
|---|---|
| **Kasa** (`CASH_MANAGEMENT`) | `Cash/register` ile kasa tanımı → `Cash/open` + açılış nakit → `cashSessionId` → giriş/çıkış hareketleri → `Cash/close` + sayılan nakit |
| **Satış** (`CASH_MANAGEMENT`) | `Sale/create` — işletme, dolu `lines` ve `payments` dizileri. Her satır hizmet/ürün, çalışan, miktar, fiyat, indirim/vergi. Ödeme pozitif ve toplamı aşmaz. Bağlı randevu **tamamlanmış** olmalı. Nakit satış, açık kasayla ilişkilendirilir. |
| **İade** | `Sale/refund` — `paymentId`, `amount`, `reason`. Güvenilir ödeme kimliği olmadan iade başlatılmaz. Nakit iadede açık oturum kontrolü yapılır. |
| **Stok** (`STOCK_MANAGEMENT`) | Ürün tanımı → stok hareketi. `Product/service-material` ile hizmete birim/tüketim bağlanır. `Product/consume` randevuya bağlı malzeme tüketir. `Product/low-stock/{businessId}` kritik stokları listeler. |
| **Komisyon** (`COMMISSION_MANAGEMENT`) | `Commission/rule` ile hesaplama koşulu → `Commission/accrue` ile tahakkuk (çalışan, matrah, hizmet/ürün/satış) → gerekirse `Commission/reverse`. |

**Gün sonu:** `Sale/daily-summary` gün özeti; kasa kapanışı sonrası `Report/dashboard` güncellenir.

---

## 10. Abonelik ve eklentiler

### 10.1 Plan ve abonelik

- Plan listesi: `Subscription/plans` (0 = aylık, 1 = yıllık).
- **Satın alma:** `Subscription/purchase` — `businessId, planId, billingPeriod, useTrial`. `useTrial=true` ücretsiz işlem **garantisi vermez**; önceki abonelik geçmişi varsa ücretli olabilir. Ücretli olasılıkta tutar ve dönemle açık onay alınır.
- **Plan değişikliği:** `Subscription/me/change-plan`. Hedef plan farklı olmalı; aktif çalışan sayısı kontrol edilir. Aylık **düşüş** dönem sonuna planlanabilir; **yükseltme** hemen uygulanır; yıllık değişimde kredi hesabı olabilir. `isScheduled`/`effectiveAt`/`chargeAmount`/`creditApplied` sonucuna göre ekran kurulur.
- **İptal:** `Subscription/me/cancel` → `cancelEffectiveAt`, `hasAccess`, `autoRenew`. İptal ve iade ayrı işlemlerdir.
- **Ödemeler:** `Subscription/me/payments` (sayfalı; `fromDate/toDate` isteğe bağlı).
- **İade:** `Subscription/me/refund` — yıllık kullanılmamış tam aylar üzerinden; aylık plan için iade sözü verilmez.

### 10.2 Eklenti (add-on) satın alma ve yönetim

- **Satın alma:** `POST subscription/addons` — `featureCode, billingPeriod, quantity`. Eklenti dönemi abonelik dönemiyle hizalıdır. Fiyat satın alma anında saklanır (snapshot). Net ve KDV her satır için ayrı hesaplanır.
- **İptal:** varsayılan **dönem sonunda** iptal (`CancelAtPeriodEnd=true`); hemen kapatma yok. Admin için `immediate=true` orantılı iade satırı üretir.
- **Adet değişikliği:** yalnız metered (kotalı) eklentilerde (SMS/WhatsApp kredisi). **Artışta** kalan süre için orantılı fark şimdi tahsil edilir; **azalış** bir sonraki yenilemede uygulanır.
- **Kota çarpımı:** add-on kotası = `DefaultQuota × Quantity`.
- **Plan kapsaması:** plan değişikliğinde yeni planın içerdiği özellik için add-on "plan tarafından karşılanıyor" (CoveredByPlan) durumuna geçer ve **faturalanmaz**; plan düşerse tekrar Active olur (çift ücret alınmaz).
- **Yenileme:** dönem yenilemede plan + aktif add-on satırları tek ödeme altında birleşir.

### 10.3 Önemli hata senaryoları

| Hata | Anlam |
|---|---|
| `EMPLOYEE_LIMIT_EXCEEDED` / `PLAN_EMPLOYEE_LIMIT_EXCEEDED` | Personel limiti aşıldı; kadro/paket sınırı gösterilir |
| `PROVIDER_NOT_CONFIGURED` | Sunucuda ödeme sağlayıcısı yapılandırılmamış |
| `ADDON_ALREADY_ACTIVE` | Eklenti zaten aktif |
| `ADDON_NOT_AVAILABLE` | Eklenti satışta değil |
| `ADDON_CANCEL_SCHEDULED` | İptal zaten planlandı |

---

## 11. Mesajlaşma, şablonlar ve teyit

### 11.1 Kanal ve izin (consent)

- Kanallar: **E-posta**, **Push**, **SMS**, **WhatsApp**.
- Gönderimden önce **izin** kontrol edilir: işlemsel (transactional) ve pazarlama (marketing) izinleri ayrı tutulur. Pazarlamada olumlu izin yoksa gönderim yapılmaz.
- **Opt-out:** müşteri `STOP` gönderirse numara opt-out listesine alınır; o kanaldan gönderim durur.
- Geliştirme/test ortamında dış çağrı yapılmaz; benzetim sonucu gerçek teslimat kanıtı değildir.

### 11.2 Şablonlar

Varsayılan Türkçe şablonlar ve değişkenleri: `{ad}`, `{işletme}`, `{personel}`, `{hizmet}`, `{tarih}`.

| Şablon | Tetikleyici |
|---|---|
| Reminder | Randevudan 24 saat önce |
| ConfirmationRequest | Randevu oluşturulunca |
| Confirmed | Onaylanınca |
| Cancelled | İptal edilince |
| Rescheduled | Ertelenince |
| NoShowFollowUp | No-show sonrası |
| ReviewRequest | Tamamlanınca değerlendirme isteği |

İşletme, bilinen bir varsayılan şablon adıyla **özel şablon** kaydedebilir (metin ≤ 500 karakter).

### 11.3 Teyit akışı (ücretsiz + premium kanal)

- Randevu oluşunca teyit isteği gönderilir (ücretsiz push/e-posta; SMS/WhatsApp premium).
- Bağlantı: `/confirm/{token}` ve `/cancel/{token}`. Token tek kullanımlık, TTL 48 saat.
- **Otomatik iptal (opsiyonel):** işletme `autoCancelUnconfirmed` açarsa, teyit isteği ≥24 saat önce gönderilmiş ve randevu hâlâ onaylanmamışsa randevu otomatik iptal edilir ("Teyit süresi doldu").

### 11.4 Kredi ve kota

- Her SMS/WhatsApp gönderimi **1 kredi** tüketir.
- Kota yoksa (`FEATURE_QUOTA_EXCEEDED`) gönderim yapılmaz; işletme ekranda "kota bitti + yenileme tarihi" uyarısı görür.
- İşletme `FreeChannelsFirst` açarsa ücretsiz kanal (push/e-posta) başarılıysa ücretli kanala düşmez.
- Harcama sınırı (spend limit) ve birim maliyet ayarı (`Messaging:UnitCost:*`) ile bütçe kontrolü yapılır.

### 11.5 Test gönderimi

`messaging/test-send` işletme sahibine test mesajı gönderir; **saatte 3** ile sınırlıdır.

---

## 12. Gelişmiş raporlar ve kapasite

### 12.1 Raporlar (`ADVANCED_REPORTING`)

Tarih aralığı en çok **93 gün**, tahmin (forecast) 1–30 gün, gruplama `day | hour | employee | service`.

| Rapor | İçerik |
|---|---|
| `occupancy` | Doluluk; kapasite = çalışma saati × personel (kaynak varsa kaynak) |
| `no-show` | No-show ve iptal oranı, trend, kanal, müşteri segmenti |
| `revenue` | Randevu başına gelir, RevPASH (saat başına gelir) |
| `heatmap` | 7/30 gün boş slot ısı haritası |
| `channels` | Kanal ROI (`(gelir − harcama)/harcama`) — `MARKETING_ATTRIBUTION` gerektirir |
| `forecast` | Son 14 günlük hareketli ortalama ile tahmin (ML yok) |
| `margins` | Hizmet marjı (iade ve komisyon sonrası) — `CASH_MANAGEMENT` + `COMMISSION_MANAGEMENT` gerektirir |

Rapor, özellik kapalıyken **403** döner; temel dashboard (günlük randevu/no-show/doluluk) her zaman açıktır.

### 12.2 Kapasite özeti

İşletme sahibi, seçilen günün (0–7 gün ileri) boşluklarını, atıl dakikayı, hareketsiz müşteri sayısını (son ziyaret > 60 gün) ve **potansiyel geliri** tek ekranda görür. Açılış tahminleri gelir garantisi değildir.

---

## 13. Tekrarlayan randevular ve yeniden rezervasyon

### 13.1 Seri randevu (`RECURRING_APPOINTMENTS`)

- Sıklık: **Haftalık / İki haftada bir / Aylık**; aralık 1–12; tekrar sayısı 1–12 (en çok 12 randevu üretilir).
- Başlangıç gelecekte olmalı (≤ 1 yıl, `UntilDate` sınırı).
- Müşteri: kayıtlı `userId` veya tam misafir bilgisi.
- **Idempotency:** aynı `RequestKey` ile tekrar, tüm parametreler aynıysa eski sonucu döndürür; farklıysa çakışma verir.
- Çakışan slotlar atlanır ve **atlananlar raporlanır**; sert çakışma (yalnız slot değil) olursa üretim durur.
- **Duraklat/devam/iptal:** iptal, serideki gelecek tüm Pending/Confirmed randevuları da iptal eder.
- **Taşıma:** bir randevuyu veya (istersen) sonrakileri de kaydırır; kısmi başarı olabilir.

### 13.2 Otomatik yeniden rezervasyon (rebooking)

- Randevu **Completed** olunca "X hafta sonra aynı saat" önerisi oluşturulur (`RebookWeeks`, varsayılan 4 hafta; süre 48 saat).
- Müşteri bağlantıyı tıklayıp kabul eder → yeni randevu otomatik oluşturulur.
- İşletme `AutoRebook` açarsa ve müşterinin **otomatik yeniden rezervasyon için ayrı izni** varsa doğrudan rezerve edilir. (Pazarlama izni tek başına yeterli değildir.)

### 13.3 Geri kazanım (reengagement) entegrasyonu

`REENGAGEMENT_AUTOMATION` açıksa, son ziyareti belirli günü geçmiş müşteriler otomatik kampa dönüştürülür: kural, zamanlama, kota (1.000/ay) ve e-posta şablonu ile geri kazanım mesajı gönderilir. Müşterinin pazarlama izni ve cooldown/maks mesaj sınırı gözetilir.

---

## 14. Kaynak, grup rezervasyonu ve walk-in kuyruğu

### 14.1 Kaynaklar (`RESOURCE_CAPACITY`)

- Kaynak türü: **Oda / Koltuk / Ekipman**; kapasite 1–10.000.
- Hizmete kaynak ve miktar bağlanır (ServiceResource).
- Çakışma kontrolü kaynak boyutuna genişler: aynı kaynakta overlap engellenir, tepe (peak) eşzamanlı kullanım kapasiteyi aşamaz.
- Kaynak tanımlıysa ve özellik açıksa, kaynak atanmadan randevu oluşmaz.

### 14.2 Grup rezervasyonu (`GROUP_BOOKINGS`)

- Hizmetin `GroupCapacity` değeri (1–1000) aynı slotta kaç kişi alınabileceğini belirler.
- Müşteri "N kişi" seçer; fiyat kişi başına uygulanır (snapshot).
- Aynı hizmet/çalışan/zaman aralığındaki grup rezervasyonları kalan koltukları paylaşabilir; aynı müşteri bir shared slota iki kez yazamaz.
- `available-slots` sorgusunda `groupSize` parametresi kullanılır.

### 14.3 Walk-in kuyruğu (`WALKIN_QUEUE`)

- Sıraya ekle (ad ≤ 100, telefon ≤ 30, hizmet/çalışan).
- Durum ilerletme (çağrıldı/tamamlandı/iptal), sıra ekranı, ortalama bekleme.
- **"Şu an müsait"** önerisi; sıradaki kişi için randevu oluşturma (`walkin/{id}/book` — idempotency anahtarı `walkin-{id}`).

---

## 15. Dinamik fiyatlandırma

`DYNAMIC_PRICING` — müşteriden ödeme alınmaz; yalnızca randevu fiyatı gösterimi/indirim uygulanır.

- **Fiyat kuralı (PriceRule):** işletme, hizmet/çalışan/gün/saat aralığı, lead-time, indirim türü (yüzde/sabit), indirim değeri, maks kullanım, geçerlilik ve öncelik.
- **Uygulama:** randevu oluştururken en yüksek öncelikli uygun kural seçilir; fiyat snapshot'ı yazılır (`ServicePrice`, `DiscountAmount`, `FinalPrice`).
- **Fiyat teklifi:** `pricing/quote` ile randevu öncesi fiyat hesaplanır.
- **Değişmezlik:** geçmiş randevunun fiyatı, hizmet fiyatı sonradan değişse bile değişmez. Kural düzenlemesi yeni sürüm oluşturur (eski randevular eski sürümü gösterir).
- **Limit iadesi:** kısıtlı kullanımlı indirim, randevu iptalinde geri verilir.

---

## 16. Müşteri güvenilirliği, kara liste ve politika

### 16.1 Güvenilirlik skoru (ücretsiz, tahsilatsız)

Skor 0–100, randevu geçmişinden hesaplanır:

- Taban 75; misafir için −10.
- Tamamlanan randevu başına +3 (en çok +15).
- No-show başına −20; geç iptal (24 saatten az kala) başına −10.
- Teyit oranına göre + (onaylanan/toplam × 10).

Skor **bilgilendirme amaçlıdır**; randevu oluşturmayı engellemez (kara liste hariç). İşletme, müşteri kartında skoru ve gerekçeyi görür.

### 16.2 İşletme politikası

- Randevu onay ekranında gösterilen politika metni (≤ 1000 karakter).
- `NoShowThreshold` (1–100) no-show eşiği.
- `AutoBlacklist` açıksa, eşiği aşan müşteri **otomatik** kara listeye alınır.

### 16.3 Kara liste

- İşletme kendi müşterisini engeller (`Blacklist` — userId, businessId, reason).
- Kaldırma gerekçeyle yapılır; geçmiş `includeRemoved=true` ile görülür.
- Mevcut "3 aktif randevu" kuralı da korunur: aynı işletmede 2 aktif gelecek randevusu olan müşterinin yeni girişimi engellenebilir.

---

## 17. Yorumlar ve yorum yanıtı

- Müşteri, tamamlanan randevusunu değerlendirir (puan 1–5, yorum 10–500 karakter).
- Yorum listeleri: `Review/user/{userId}` ve `Review/business/{businessId}`.
- Gizleme/gösterme moderasyon işlemleridir.
- **Yorum yanıtı** (`REVIEW_REPLY`, premium): işletme sahibi yorum başına **tek** yanıt yazar/düzenler/siler (metin 1–2000 karakter). Halka açık sayfada yanıt görünür. Yalnızca sahip yazabilir.

---

## 18. Referans (referral) ve keşif

- **Referans:** işletme, davet kodu üretir; davet eden ve edilen mevcut müşteriler olmalıdır (farklı kişiler). Ödül (ücretsiz ay/kredi) bu aşamada yalnızca **kayıt + rapor** olarak tutulur; otomatik ödül sonraki fazdadır.
- **Keşif (çekirdek):** arama sıralaması rating + mesafe + "bugün müsait" + fiyat aralığı + hizmet. "En yakın müsait saat" gösterimi.
- **Öne çıkan işletme (premium altyapı):** `Business.IsFeatured` / `FeaturedUntil` platform yöneticisi tarafından yönetilir.

---

## 19. Otomasyonlar ve arka plan işleri

| İşçi (worker) | Sıklık | Görev |
|---|---|---|
| **E-posta kuyruğu** | olay tabanlı | E-posta gönderimi; 3 deneme; başarısızsa log'a dead-letter |
| **Push kuyruğu** | olay tabanlı | Push gönderimi; 3 deneme; geçersiz token'ları devre dışı bırakır |
| **Randevu iş akışı** | 5 dk | Hatırlatma, otomatik tamamlama, otomatik no-show, mesaj taraması |
| **Bekleme/teklif süpürücü** | 5 dk | Teklif süresi, yeniden rezervasyon, geri kazanım |

**Randevu iş akışı ayrıntısı:**

1. **Hatırlatma:** onaylı, hatırlatılmamış ve ≤24 saat kala randevu → hatırlatma e-postası (yalnız hesap sahibi; misafir atlanır).
2. **Otomatik tamamlama:** onaylı ve başlangıcı 1 saatten fazla geçmiş → Completed (sistem).
3. **Otomatik no-show:** Pending ve başlangıcı 1 saatten fazla geçmiş → NoShow (sistem).
4. **Mesaj taraması:** teyit isteği, hatırlatma ve teyit-süresi-doldu otomatik iptali.

**Bekleme/teklif süpürücüsü ayrıntısı:**

1. Süresi geçen teklifleri Expired yapar.
2. Boşalan pencereleri işleyip bekleme listesine sunar.
3. Yeniden rezervasyon önerilerini oluşturur/otomatik rezerve eder/bildirir.
4. Deneme bitiş hatırlatması + geri kazanım kampanyalarını çalıştırır.

---

## 20. Hata kodları sözlüğü

| Kod | HTTP | Anlam |
|---|---|---:|---|
| `FEATURE_NOT_ENABLED` | 403 | İşletme bu özelliğe sahip değil / kapalı |
| `FEATURE_QUOTA_EXCEEDED` | 409 | Dönemsel kota bitti |
| `FEATURE_NOT_IN_PLAN` | 403 | Plan değişikliği bu özelliği düşürür |
| `ADDON_ALREADY_ACTIVE` | 409 | Eklenti zaten aktif |
| `ADDON_NOT_AVAILABLE` | 400 | Eklenti satışta değil |
| `ADDON_CANCEL_SCHEDULED` | 409 | Zaten iptal planlandı |
| `FEATURE_CORE_IMMUTABLE` | 400 | Çekirdek özellik kapatılamaz |
| `PLAN_CHANGE_BLOCKED` | 409 | Add-on/limit nedeniyle plan değişemez |
| `FORBIDDEN` | 403 | İşletme/rol yetkisi yok (çapraz kiracı) |
| `CONFLICT` | 409 | Kayıt veya müsaitlik çakışması |

> Mobil uygulama, `403 FEATURE_NOT_ENABLED` durumunda **upsell** (fiyat + "Satın al"), `409 FEATURE_QUOTA_EXCEEDED` durumunda **kota bitti** modalı (kalan 0, yenileme tarihi, "Kredi yükle") gösterir.
