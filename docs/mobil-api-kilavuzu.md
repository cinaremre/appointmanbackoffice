# Rezervise mobil API entegrasyon kılavuzu

Bu kılavuz iOS ve Android uygulamalarında müşteri, işletme sahibi ve çalışan ekranlarını geliştiren ekip içindir. Bir ekranı bağlarken önce aşağıdaki iş akışından gereken kimlikleri belirleyin. Tam yol, sorgu parametreleri, gövde tipi, başarı değeri ve JSON alanları için [176 HTTP işleminin referansını](mobil-api-referansi.md) kullanın.

## 1. Bağlantı ve ortak istemci

Mobil hostun köküne `/api` eklenir. Örneğin HTTPS geliştirme profilinde giriş adresi `https://localhost:7218/api/Auth/login`; HTTP profili 5096 portundadır. Fiziksel telefonda `localhost` telefonu gösterir. Ortama ait, cihazdan erişilebilir hostu yapılandırın. Back office token'ları ve `/api/v1/admin` yolları ayrı hosta aittir. Development ortamında çalışan mobil hostun Swagger tanımı `/swagger/v1/swagger.json` yolundadır. [Host yapılandırması](../Rezervise.Api.Mobil/Program.cs) · [Yerel profiller](../Rezervise.Api.Mobil/Properties/launchSettings.json)

| İstek parçası | Mobil istemcinin davranışı |
|---|---|
| JSON | Gövdede `Content-Type: application/json`. Alan adları camelCase. Kimlikler çoğunlukla UUID metnidir. Adres hiyerarşisinde il, ilçe, semt ve mahalle kimlikleri sayıdır. |
| Kimlik | Korumalı uçlarda `Authorization: Bearer <accessToken>`. Kaynak kimliği ile çağıranın kimliğini ayrı tutun. Örneğin randevudaki `userId` müşteri, `employeeId` çalışan kaydıdır. |
| Dil | `Accept-Language: tr` veya `en`. JWT'deki kullanıcı dili önceliklidir, ardından başlık, ardından Türkçe gelir. Kategori uçlarındaki açık `lang` parametresini ayrıca gönderin. |
| Tarih | Randevu anlarını ISO 8601 UTC ve `Z` ekiyle gönderin. İşletme mesaisi yerel duvar saatidir. Sunucu işletme saatine yapılandırılan sabit farkla geçer (varsayılan UTC+3). Kullanıcı başka ülkedeyken de işletme gününü esas alın. |
| Takip | Destek ve tanılama için yanıttaki `X-Correlation-Id` başlığını HTTP durumuyla birlikte saklayın. |
| Sayfalama | Her listenin kendi varsayılanı vardır. Örneğin işletme araması 1/20, kullanıcının randevuları 1/10 ile başlar. Bu uçlar `value` içinde dizi döndürür. Toplam sayfa alanı beklemeyin. |

### Yanıtı nasıl okumalı?

Başarılı randevu oluşturma yanıtının örneği aşağıdadır. `value` işlemin tipine göre UUID, nesne, sayı, boolean veya liste olabilir. Başarısızlıkta değer tiplerinin varsayılanı da gelebilir. Veriyi ancak `isSuccess` doğruysa kullanın.

```json
{"isSuccess":true,"isFailure":false,"error":null,"value":"ceca5eb6-ddc7-4a4e-bf97-cfd02a29c7b2"}
```

| Gelen yanıt | İstemcide karşılığı |
|---|---|
| `error.code`, `error.key`, `error.message` içeren Result | Akışı kod ve varsa anahtarla yönetin. Lokalize mesajı gösterin. Örneğin randevu oluştururken saat dolmuşsa HTTP **400** ve `error.code = "CONFLICT"` gelir. Randevu detayında sahiplik hatası HTTP **404** içinde `FORBIDDEN` olarak dönebilir. |
| `StatusCode`, `Code`, `Message`, `CorrelationId` | İstisna middleware'i PascalCase JSON yazar. `Code = "validation_error"` için `Errors` alanı, alan adı → mesaj dizisi sözlüğüdür. Formdaki ilgili kontrole bağlayın. |
| `title`, `status`, `errors` | Bozuk JSON veya model bağlama hatasında ASP.NET doğrulama yanıtı gelebilir. Alan adında JSON yolu bulunabilir. |
| 401 / 403 | Giriş uçlarında kimlik bilgisi veya hesap durumunu ele alın. Korumalı çağrıda 401 için tek yenileme deneyin. 403 için işlem yetkisini yeniden değerlendirin. Gövdesiz yanıtı destekleyin. |
| 429 | `Retry-After` saniyesini kullanın. Doğrulama kodu yeniden gönderiminde `error.retryAfterSeconds` da vardır. Genel hız sınırı farklı bir JSON şekli döndürebilir. |
| 409, 5xx, bağlantı kopması | Çakışmada güncel kaydı yeniden okuyun. Sonucu belirsiz bir yazma işleminde otomatik tekrar ancak işlem özelinde güvenliyse yapılmalı. |

[Result zarfı](../Rezervise.Application/Common/Results/Result%7BT%7D.cs) · [Hata biçimleri](../Rezervise.Api.Mobil/Middleware/GlobalExceptionMiddleware.cs) · [Hız sınırı](../Rezervise.Api.Mobil/RateLimiting/RateLimitingExtensions.cs)

## 2. Kayıttan açık oturuma

1. `POST /api/Auth/register` çağrısında müşteri için `role: 0`, işletme sahibi için `role: 1` kullanın. Müşteride e-posta isteğe bağlıdır. İşletme sahibinde e-posta zorunludur. Her iki rolde telefon gerekir. Ad ve soyad ayrı ayrı 2–50 karakterdir. Parola 8–128 karakter ve en az bir büyük harf, küçük harf, rakam ve sembol içermelidir. Doğum tarihi veriliyorsa sunucunun 18 yıl önceki anından önce olmalıdır. Çalışan hesabı işletmedeki çalışan kaydına bağlanır.
2. Kayıt başarısında `value` kullanıcı kimliğidir. Telefon doğrulama ekranına kayıt telefonunu taşıyın. SMS kodunu başındaki sıfırları koruyan bir metin olarak `POST /api/Auth/verify-phone` ile gönderin. Alternatif olarak e-postadaki token `GET /api/Auth/verify-email?token=...` veya aynı yola `POST {"token":"..."}` ile doğrulanır. Aktif hesapta giriş için bu iki kanaldan birinin doğrulanması yeterlidir.
3. Kod gerekirse telefon için `POST /api/Auth/resend-phone-code` ile `phoneNumber`, e-posta için `POST /api/Auth/resend-verification` ile `email` gönderin. Yeniden gönderimin başarılı yanıtı hesabın varlığını veya teslimatı kanıtlamaz.
4. `POST /api/Auth/login` gövdesindeki **`email` alanı hem e-posta hem telefon numarası kabul eder**. Başarıda `value.userId`, `role`, `languageCode`, `accessToken`, `refreshToken`, `expiration` ve `pendingBusinessApproval` okunur. `Auth.PhoneNotVerified` gelirse doğrulama ekranına dönün. Kilitli veya devre dışı hesap yanıtını ayrı gösterin.
5. Token çiftini cihazın güvenli saklama alanına birlikte yazın. `POST /api/Auth/refresh-token` gövdesi hem mevcut `accessToken` hem `refreshToken` ister. Başarıda ikisini ve süreyi birlikte değiştirin. Aynı anda birden fazla 401 gelirse tüm istekler tek yenilemenin sonucunu beklesin. Önceki refresh token'ın tekrar kullanılması güncel oturumun iptaline yol açabilir. Yenileme yanıtı kaybolursa aynı eski token'ı döngüde göndermeyin. Yenileme reddedildiğinde giriş isteyin.

**Örnek istek gövdeleri** (sırasıyla kayıt, telefon doğrulama ve giriş; numara ve kod temsili)

```json
{"firstName":"Deniz","lastName":"Örnek","phoneNumber":"+905551112233","password":"Ornek!Parola9","role":0,"languageCode":"tr"}
```
```json
{"phoneNumber":"+905551112233","code":"042681"}
```
```json
{"email":"+905551112233","password":"Ornek!Parola9"}
```

Profil güncellemeleri `PUT /api/User/profile`, dil değişikliği `PUT /api/User/language`, parola değişikliği `POST /api/User/change-password` üzerinden yapılır. Hesap silme `POST /api/User/delete-account` ile güncel parola gerektirir. Çıkışta oturum verisini cihazdan temizleyin. Bildirim kaydını kaldıracaksanız bunu token hâlâ geçerliyken yapın. [Giriş işleyicisi](../Rezervise.Application/Features/Users/Commands/Login/LoginCommandHandler.cs) · [Yenileme ve tekrar kullanım denetimi](../Rezervise.Application/Features/Users/Commands/RefreshToken/RefreshTokenCommandHandler.cs)

## 3. Müşteri akışı — işletme bulma ve randevu alma

| Sıra | Çağrı | Sonraki ekrana taşınan veri |
|---|---|---|
| 1. Konumu seç | Misafir için `GET /api/Autocomplete?type=city&q=ank&limit=10`. Arama en az üç karakter ister. Girişten sonra `GET /api/Address/cities` ve `/api/Address/districts/{cityId}` ile seçim de yapılabilir. | Seçilen il veya ilçe kimliği. Üst konum değişince alt seçimleri temizleyin. |
| 2. İşletme ara | `GET /api/Business/search?cityId={cityId}&pageNumber=1&pageSize=20`. İl veya ilçe gerekir. Oturum varsa ve ikisi de boşsa sunucu profildeki konumu dener. Hizmet odaklı arama için `/api/Business/search-by-service`. | Sonuçtaki `id` → `businessId`. Arama listesindeki adres ve iletişim alanları metindir. Korumalı işletme detayında adres nesne, iletişim alanları `{ "value": "..." }` biçimindedir. |
| 3. Hizmet seç | Oturumla `GET /api/Service/business/{businessId}`. Kategori kimliği ile hizmetin kendi kimliğini ayrı saklayın. | Hizmet `id` → `serviceId`. Süre dakika, fiyat nullable'dır. Fiyat verilmediyse ekranda ücretsiz göstermeyin. |
| 4. Çalışan seç | Oturumla `GET /api/businesses/{businessId}/employees/available?serviceId={serviceId}`. Belli bir **ana** göre süzmek için `appointmentDate` de verilebilir. | Çalışan `id` → `employeeId`. Hizmet veya işletme değişirse çalışan ve saat seçimini temizleyin. |
| 5. Gün ve saat seç | `GET /api/Appointments/available-slots?businessId={b}&employeeId={e}&serviceId={s}&date=2027-01-06T09:00:00Z`. Bu uç anonimdir. `date` işletme saatine çevrilerek takvim günü alınır. | `value[]` içindeki `isAvailable: true` satırının `startTime` değerini saklayın. Boş listeyi ve tüm satırların dolu olmasını destekleyin. |
| 6. Randevuyu kaydet | Oturumla `POST /api/Appointments`. Aşağıdaki gibi bir gövde ve bu işlem için üretilen `Idempotency-Key` başlığını gönderin. | Başarıdaki UUID → `appointmentId`. Ardından `GET /api/Appointments/{id}` ile durum ve bitiş saatini okuyun. |

**Örnek.** Aşağıdaki kimliklerin yerine önceki adımlardan dönen gerçek değerleri koyun. Saat, seçilen satırdaki UTC başlangıcıdır. UTC+3 yapılandırmasında bu örnek işletme saatine göre 12.00'dir.

```http
POST /api/Appointments
Authorization: Bearer <accessToken>
Content-Type: application/json
Idempotency-Key: d7df11c7-1bee-457c-97a6-c0a26bfc6d69

{
  "userId": "a32898e0-b7c3-4f84-962d-3f2dd00611e1",
  "businessId": "7845ccad-1413-473b-b9af-a18d8c1bde26",
  "serviceId": "24a8b850-049b-478e-81af-1af02d72c803",
  "employeeId": "368d2689-c3e1-4550-ae7b-a348bc4b6c0a",
  "appointmentDate": "2027-01-06T09:00:00Z",
  "notes": "İlk ziyaretim."
}
```

**Saat seçimi rezervasyon oluşturmaz.** Sunucu yazarken işletmenin aktifliğini ve onayını, hizmet ve çalışanın aynı işletmeye bağlılığını, çalışanın hizmeti verebilmesini, mesaiyi, özel kapanışları, onaylı izinleri ve tampon süreyle çakışmayı yeniden kontrol eder. Slot adayları 15 dakika adımla üretilir. Oluşturma ayrıca başlangıcın gelecekte, işletme yerel saatinde 06.00–23.59 arasında ve dakikanın beşin katı olmasını ister. Not en fazla 500 karakterdir. Gece vardiyasında takvimden dönen bir saat yazma doğrulamasına takılabilir.

**Çift dokunma ve ağ kesintisi.** Anahtarı ilk gönderimden önce üretin. Aynı müşteri işleminin aynı gövdeyle tekrarında aynı anahtarı kullanın. Anahtar çağıran kullanıcı kapsamında saklanır ve önceki randevu kimliğini döndürebilir. Saat, çalışan veya müşteri değişince yeni anahtar üretin. Slot çakışmasında takvimi yeniden çekip başka saat seçtirin. Aynı işletmede iki gelecek aktif randevusu olan müşteri için çakışmasız üçüncü girişim reddedilir ve işletme kara listesi kaydı oluşturabilir. Üç farklı işletmede kara listeye girilmesi hesap kilidine yol açabilir. [Oluşturma kuralları](../Rezervise.Application/Features/Appointments/Commands/CreateAppointment/CreateAppointmentCommandHandler.cs) · [Saat üretimi](../Rezervise.Application/Features/Appointments/Queries/GetAvailableSlots/GetAvailableSlotsQueryHandler.cs)

## 4. Randevudan sonraki ekranlar

| İşlem | Önkoşul ve sonuç |
|---|---|
| Liste ve geçmiş | Müşteri `GET /api/Appointments/user/{userId}`, işletme `GET /api/Appointments/business/{businessId}` kullanır. Bir randevunun olayları `GET /api/AppointmentHistory/appointment/{appointmentId}` ile alınır. Detaydaki `status` metindir. |
| Onayla | `POST /api/Appointments/confirm`. İşletme sahibi veya yönetici, `Pending → Confirmed`. Gövdede `appointmentId` ve `businessId` kullanın. Yetki, randevunun gerçek işletmesinden hesaplanır. |
| Yeniden planla | `POST /api/Appointments/reschedule` ile `appointmentId`, `newAppointmentDate` ve çalışan değişiyorsa `newEmployeeId`. Müşteri, yetkili işletme tarafı veya atanmış çalışan. Yeni saati yeniden sorgulayın. `Pending` ve `Confirmed` kayıtlar başarıdan sonra `Pending` olur. |
| İptal et | `POST /api/Appointments/cancel` ile `appointmentId` ve isteğe bağlı `reason`. Gelecekteki `Pending` veya `Confirmed` kayıt `Cancelled` olur. Müşterinin iptal ve ertelemesinde eski randevuya 2 saatten az kaldıysa işlem reddedilir. İşletme tarafı ve atanmış çalışan bu iki saat sınırından muaftır. |
| Tamamla | `POST /api/Appointments/complete`. İşletme sahibi veya yönetici, başlangıç zamanı gelmiş `Confirmed → Completed`. |
| Gelmedi olarak işaretle | `POST /api/Appointments/no-show` ile `appointmentId`. İşletme tarafı veya atanmış çalışan, başlangıç zamanı gelmiş `Pending` ya da `Confirmed → NoShow`. |
| Yorum yap | `POST /api/Review`. Yorum yapan müşterinin aynı işletmedeki tamamlanmış randevusu gerekir. Gövde tipinde nullable görünen `appointmentId` bu işlem için zorunludur. Randevu başına tek yorum vardır. Favoriler ise ayrı bir kullanıcı–işletme ilişkisidir. |

`Completed`, `Cancelled` ve `NoShow` son durumlardır. Bir işlemden sonra detay ve listeyi yenileyin. Onaylı randevular için 24 saatlik hatırlatma penceresi vardır. Arka plan servisi beş dakikada bir tarar. Mevcut sorgu otomatik tamamlama veya gelmedi geçişi için yalnızca bir saatlik eşiğe **tam denk gelen** başlangıçları eşleştirir. Telefonda süre dolunca kendiliğinden son durum üretmeyin. [Durum makinesi](../Rezervise.Domain/Entities/Appointment.cs) · [Arka plan sorgusu](../Rezervise.Api.Mobil/Workflow/AppointmentWorkflowBackgroundService.cs)

**Çalışana göre ajanda.** `GET /api/Appointments/business/{businessId}` imzası `employeeId` kabul ediyor, ancak mevcut işleyici bu filtreyi sorguya uygulamıyor. Ayrıca listedeki DTO'ya `employeeId` atamadığı için bu alan boş UUID olarak gelir. Listeyi bir çalışana aitmiş gibi göstermeyin. Tek randevuda atamayı göstermek için detay ucundaki `employeeId` kullanılabilir. Tam ve sayfalanmış çalışan ajandası için sunucu tarafındaki filtre ve DTO eşlemesinin düzeltilmesi gerekir. [İşletme listesi](../Rezervise.Application/Features/Appointments/Queries/GetAppointmentsByBusiness/GetAppointmentsByBusinessQueryHandler.cs) · [Randevu detayı](../Rezervise.Application/Features/Appointments/Queries/GetAppointmentById/GetAppointmentByIdQueryHandler.cs)

**Yorum formu.** `rating` 1–5 arasında tam sayı, `comment` 10–500 karakterdir. [Yorum doğrulaması](../Rezervise.Application/Features/Reviews/Commands/AddReview/AddReviewCommandValidator.cs)

## 5. İşletme kurulumu ve çalışan takvimi

1. İşletme sahibinin giriş yanıtındaki `pendingBusinessApproval` en az bir işletmesinin onay beklediğini belirtir. `GET /api/Business/owner/{ownerId}` ile işletmeleri alın. Seçili işletmenin durumunu kendi detayındaki `isApproved`, `isActive`, `isClosureRequested` alanlarından okuyun.
2. `POST /api/Business` ile kategori, adres, iletişim bilgileri ve isteğe bağlı haftalık saatleri gönderin. İşletme kaydında `phoneNumber` ve `email` için `{"value":"..."}` nesneleri kullanılır. Kayıt sonrası back office onayı randevu kabulünün önkoşuludur. `deactivate` kapatma talebi açar. İnceleme sürerken işletme çalışabilir, `cancel-closure` talebi geri çeker.
3. Hizmet için `ServiceCategory` ağacından hizmet kategorisini alın. `POST /api/Service` ile işletme, kategori, ad, süre, para birimi ve varsa fiyatı bağlayın. Çalışan için `POST /api/businesses/{businessId}/employees` kullanın. `createAccount: true` ise `accountEmail` ve `password` gerekir. Hesap sonradan `/api/employees/{id}/account` yoluyla da bağlanabilir. Kullanıcı hesabının UUID'si ile çalışan kaydının UUID'sini ayrı tutun.
4. Rezervasyon için çalışan–hizmet eşleşmesi `EmployeeService` kaydıdır. İşletme sahibi `POST /api/Service/{serviceId}/employees` ile bir veya birden fazla çalışanı hizmete bağlar; `DELETE /api/Service/{serviceId}/employees/{employeeId}` ile bağı kaldırır. Hizmete bağlı çalışanları `GET /api/Service/{serviceId}/employees` ile listeleyin. Çalışan bazında ise `GET /api/employees/{employeeId}/services` okuyun, `PUT /api/employees/{employeeId}/services` ile listeyi tek seferde eşitleyin. Hizmet ve çalışan oluşturma otomatik bağ kurmaz; uygun çalışanlar sorgusu bu bağı kontrol eder. Boş yanıtta keyfî çalışan seçmek oluşturma aşamasında reddedilir.
5. `GET /api/employees/{id}/permissions` ile çalışanın etkin izinlerini okuyun. Kendi iznini istemek, başkasının takvimini düzenlemek ve personel hesabı açmak farklı izinlerdir. Haftalık saatler `PUT /api/employees/{id}/working-hours` için gövde doğrudan bir JSON **dizisidir**. Tarihe özel saatler, işletme kapanışları ve izin kayıtları ayrı kaynaklardır.
6. İzin oluşturma ve onay için `/api/employees/{employeeId}/leaves` ailesini kullanın. Kaydın gerçek durumunu okuyun. Aktif randevuyla çakışma onayı engelleyebilir. Özel mesai için `/api/employees/{employeeId}/special-working-hours` kaynağını kullanın. İşletmenin özel kapanışı mevcut randevuları silmez. Takvimi güncelledikten sonra etkilenen günün randevularını ve slotlarını ayrı ayrı yenileyin.

Takvimde tam günlük özel kapanış tüm günü kapatır. İşletmenin haftalık kapalı günü de çalışan mesaisinin önüne geçer. Açık günde sunucu önce onaylı özel çalışan saatini, sonra çalışanın haftalık saatini, sonra işletmenin haftalık saatini kullanır. Molalar, onaylı izinler, kısmi kapanışlar ve randevu çakışmaları kullanılabilir aralığı daraltır. Haftalık saat gönderirken `dayOfWeek` için Pazar 0, Pazartesi 1, Cumartesi 6'dır. Örneğin pazartesi mesaisi `{"dayOfWeek":1,"startTime":"09:00:00","endTime":"18:00:00","isClosed":false}` biçimindedir. [Takvim öncelikleri](../Rezervise.Domain/Availability/AvailabilityPolicy.cs)

## 6. Bildirimler, bekleme listesi ve ticari işlemler

| Ekran | Kaynaklar arasındaki bağımlılık |
|---|---|
| Bildirimler | Giriş ve cihaz izninden sonra `POST /api/Notification/user/{userId}/device-token` ile `{"token":"<FCM token>","platform":0}` gönderin (Android 0, iOS 1). FCM token'ı değişince yeniden kaydedin. Çıkışta aynı yola DELETE ve `{"token":"..."}` gönderin. Bildirime dokunulunca ilgili kaydı sunucudan okuyun. Okunmamışlar ucu bir liste döndürür. [FCM kurulumu](integrations/fcm-push-setup.md) |
| Bekleme listesi | Müşteri `join` ile kayıt kimliği alır. İşletme `offers` ile teklif kimliklerini üretir. Müşteri `accept` için kendisine ait **teklif** kimliğini kullanır. Teklif penceresi 10 dakikadır. Kabul sırasında aynı işletme ve başlangıçta aktif randevu kontrol edilir. Başarıda teklif kabul edilir, diğer bekleyen teklifler geçersizleşir ve kayıt karşılanmış olur. **Dönen kimlik teklifindir. Bu handler randevu oluşturmaz.** İstemciye kesin randevu göstermek için ayrıca randevu kaydı doğrulanmalıdır. Mobil controller'da müşterinin tekliflerini listeleyen GET yoktur. [Kabul işleyicisi](../Rezervise.Application/Features/Waitlist/Commands/AcceptWaitlistOffer/AcceptWaitlistOfferCommandHandler.cs) |
| Paket / seans | Paket tanımı → satın alma → müşteriye ait `customerPackageId` → randevuya hak ayırma → tüketme veya serbest bırakma. Bakiye ekranı `GET /api/Package/{customerPackageId}/balance` ile güncellenir. |
| Satış / kasa | Kasa tanımı → kasa oturumu açma → satış ve ödeme satırları → hareketler → kasa kapama. İade için ödeme kimliği gerekir. Satış kimliğini ödeme kimliği olarak kullanmayın. Günlük özet için işletme ve gün gönderilir. Yeniden açılan satış ekranında ödemeyi kendiliğinden tekrar göndermeyin. |
| Stok / prim | Ürün → stok hareketi. Hizmet sarfiyatında hizmet–malzeme reçetesi ve tüketim kaydı gerekir. Düşük stok listesi işletme bazındadır. Prim kuralı tanımlandıktan sonra tahsilat üzerinden tahakkuk ve gerektiğinde ters kayıt yapılır. |
| Sayfa / kampanya | Yayınlanan işletme sayfası slug ile anonim okunur. İzleme olayı, kampanya harcaması ve randevuya atıf ayrı işlemlerdir. ROI sorgusuna kampanya kimliği, sayfa istatistiğine işletme kimliği verilir. |
| İzin / geri çağırma | İletişim tercihinde işletme, müşteri, kanal ve amaç birlikte kullanılır. Pazarlama gönderiminden önce `Consent/can-contact` kontrol edilir. `Reengagement` akışı kural → adaylar → bildirildi işaretidir. |
| İçe aktarma | `Import/create` içine dosya adı ve CSV metni JSON olarak verilir. Dönen iş kimliği ile `execute`, ardından `result/{importJobId}` çağrılır. Tamamlanmış işi yeniden yürütmeyin. |
| Rapor / abonelik | `Report/dashboard` işletme ve tarihle okunur. Abonelik planı, atama ve özellik istisnası yönetici işlemleridir. Bir ekranın görünür olması sunucunun rol, sahiplik, özellik veya kota denetimlerini karşılamaz. |

## 7. Mobil kabul senaryoları

| Senaryo | Beklenen sonuç |
|---|---|
| E-postasız müşteri kaydı, telefon doğrulaması ve telefonla giriş | OTP doğrulamasından sonra aynı numara `login.email` alanıyla kullanılabilir. Uygulama randevu sahibi olarak girişteki `userId` değerini kullanır. |
| Misafir işletme araması ve ardından giriş | Şehir/ilçe seçimiyle arama çalışır. Korumalı detay veya çalışan seçimi öncesinde giriş istenir ve seçilen işletme korunur. |
| İki cihaz aynı saati seçer | Başarılı cihaz randevu UUID'sini alır. Diğeri hata kodunu okuyup slotları yeniler. |
| Randevu kaydedilirken bağlantı kesilir | Aynı kullanıcı, aynı istek ve aynı idempotency anahtarı ile tekrar gönderildiğinde ikinci kayıt oluşmaz. |
| Birden çok ekran aynı anda 401 alır | Tek yenileme çağrısı yapılır. Bekleyen istekler yeni access token'ı kullanır. |
| Cihaz saat dilimi değişir | Ekranda gösterim değişse bile gönderilen UTC anı ve seçilen işletme günü korunur. |
| Müşteri randevusunu son iki saatte iptal etmeye çalışır | İş kuralı hatası gösterilir ve randevu ekrandan silinmez. |
| Onaylı randevu ertelenir | Yeni saatte durum tekrar `Pending` olarak okunur. Tamamlanana kadar yorum eylemi açılmaz. |
| Aynı telefonda kullanıcı değişir | Eski cihaz kaydı çıkış sırasında kapatılır. Randevu, profil, bildirim önbellekleri yeni hesaba taşınmaz. |

Örnekler depodaki mobil controller'lar, MediatR işleyicileri, doğrulayıcılar ve domain kurallarına dayanır. Canlı dağıtımın sürümü, işletme saat farkı, SMS/e-posta teslimatı ve FCM sağlayıcı ayarları ortam bazında doğrulanmalıdır. [Uç nokta ve alan referansı](mobil-api-referansi.md) · [Uygulama testleri](../Rezervise.Tests/Application)
