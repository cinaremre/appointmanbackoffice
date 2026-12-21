# Rezervise Mobil API • Uygulama geliştiren yapay zekâ için entegrasyon rehberi

14 Aralık 2026 · Kaynak sürümü `ea832cd` · [Mobil API](../Rezervise.Api.Mobil) · [İş kuralları](../Rezervise.Application/Features)

Bu belgeyi mobil istemci için uygulama talimatı olarak kullan. Önce ilgili akışı oku, ardından **Ek A** içinde yöntem ve yolu ara. Gövde ile `value` tipini **Ek B** içinde bul. Son olarak ilgili satırdaki işleyiciden yetki, doğrulama ve yan etkileri kontrol et. Önceki mobil kılavuz ve referansla çelişen çalışan rotalarında, hizmet atamalarında ve aboneliklerde bu sürümü esas al. Kod değişmişse güncel controller, validator ve işleyiciyi birlikte incele.

**Kapsam** 34 controller, 182 işlem, eski istemciler için üç ek yol ile toplam 185 yöntem/yol. Backoffice API farklı bir uygulamadır. Buradaki eksiği backoffice rotası çağırarak kapatma. Bu çalışma statik kaynak incelemesidir. Canlı sunucudaki sürüm, yetkiler, dış sağlayıcılar ve yanıtlar ayrıca doğrulanmalıdır.

[İstemci](#istemci) · [Oturum](#oturum) · [Keşif](#kesif) · [Rezervasyon](#rezervasyon) · [Ajanda](#ajanda) · [İşletme](#isletme) · [Takvim](#takvim) · [Abonelik](#abonelik) · [Yan akışlar](#yan) · [Testler](#test) · [Uçlar](#uclar) · [Alanlar](#alanlar)

<a id="istemci"></a>
## 1. İstemciyi kurarken

- Ortamdan tek bir mobil sunucu adresi al. Aşağıdaki kısa yolların önüne bir kez `/api` ekle. Yerel profillerde `https://localhost:7218` ve `http://localhost:5096` bulunur. Fiziksel cihazda localhost cihazın kendisidir. Canlı adresi tahmin etme.
- JSON anahtarları camelCase. Gövde varsa `Content-Type: application/json` gönder. DELETE gövdelerini de taşı. Sorguda opsiyonel boş parametreleri atla. UUID, telefon, e-posta, tarih ve serbest metni URL kodla. `+` işaretini koru.
- JWT gereken isteklere `Authorization: Bearer <accessToken>` ekle. Her çağrıya izlenebilir bir `X-Correlation-Id` ver. `Accept-Language: tr` veya `en` gönder. JWT dil bilgisi başlıktan önce gelir, varsayılan Türkçedir. Token, OTP, parola, müşteri bilgisi ve tam istek gövdelerini loglama.
- `Açık` anonim erişim demektir. `JWT` asgari koşuldur. İşleyici ayrıca sahiplik, rol, işletme ilişkisi, çalışan izni veya kayıt durumu arayabilir. Kullanıcı arayüzünde buton saklamak yeterli yetki denetimi sağlamaz. 403 üzerine başka kimlikle tekrar deneme.
- `Guid` JSON metni, `decimal` JSON sayısıdır. Para hesabında ondalık hassasiyet kullan. `T?` null olabilir. Null kabulü, bir alanın her iş akışında atlanabileceği anlamına gelmez. Tipi enum olan alanda sayısal değeri kullan. Sunucunun eklediği `...Name` gösterim amaçlı olabilir. `LoginResponse.role` ve `AppointmentDto.status` metindir, `UserDto.role` sayısaldır. Tanımsız durumları koru ve işlemleri sınırla.
- `GET /health` uygulama düzeyinde sağlık kontrolüdür (200/503). Swagger etkinse `/swagger/v1/swagger.json` ile şemayı kontrol edebilirsin. Genel kilit simgesi tek başına yetki kanıtı değildir. Sağlık, metrik ve Swagger yollarını mobil iş akışına ekleme.

### Yanıtı ekrana vermeden önce

Örnek başarılı liste

```json
{"isSuccess":true,"isFailure":false,"error":null,"value":[]}
```

1. HTTP durumunu ve gövde varlığını kontrol et. Başarı için hem 2xx hem de normal sonuç zarfında `isSuccess=true` ara. Hata zarfında `value` sıfır UUID veya varsayılan bir değer olabilir. Kaydetme.
2. Sonuç hatasında `error.code`, `error.key`, `error.message`, `error.retryAfterSeconds` alanlarını oku. Middleware ayrıca `StatusCode`, `Code`, `Message`, `Errors`, `CorrelationId` döndürebilir. Model bağlama hatalarında `title/status/errors`, 401/403'te boş gövde bekle. Alan adlarında iki harf düzenini de karşıla.
3. 400 içinde çakışma, bazı liste uçlarında 404 içinde yetki hatası gelebilir. Önce makine kodunu değerlendir. Doğrulama hatalarını ilgili alana bağla. 409'da güncel veriyi al. 429'da `Retry-After` veya gövdedeki süreyi uygula. Ağ hatasını boş listeye çevirme.
4. Liste bekliyorsan `value` gerçekten dizi mi kontrol et. Ödeme geçmişi gibi sayfalı nesnelerde `value.items` kullan. Başarılı `null`, boş dizi ve sözleşme hatasını ayrı göster. Bir GUID dönünce DTO gibi okumak yerine ilgili kaydı yenile.
5. GET için geçici hatalarda sınırlı, artan aralıklı tekrar uygula. Yazma isteği zaman aşımına uğradığında önce sonucu doğrula. Ödeme, teklif, stok, satış veya paket hareketini otomatik tekrar etme. İstemcide aynı işlemin ikinci kez gönderilmesini kilitle.

<a id="oturum"></a>
## 2. Kayıt → doğrulama → giriş → oturum

1. `POST Auth/register` gönder. Ad ve soyad 2–50 karakter, telefon 10–15 rakam ve ülke koduyla standart biçimde, parola 8–128 karakter ve büyük/küçük harf, rakam, özel karakter içersin. Doğum tarihi gönderiliyorsa 18 yaş denetimi var. Müşteri `role=0` için e-posta opsiyonel, işletme sahibi `role=1` için gerekli. Konum seçildiyse sayısal `cityId/districtId` kullan. `User.PhoneTaken` veya `User.EmailTaken` halinde otomatik yeni kayıt açma. Başarıdaki UUID kullanıcı kimliğidir.
2. `POST Auth/verify-phone` ile aynı `phoneNumber` ve baştaki sıfırları koruyan metin `code` gönder. Tekrar için `POST Auth/resend-phone-code` kullan. E-posta alternatifinde bağlantıdan alınan token ile **tek** yöntem seç. `GET Auth/verify-email?token=...` ya da `POST Auth/verify-email` gövdesinde `token` gönder. `POST Auth/resend-verification` e-posta alır. Sessiz başarı kaydın varlığını kanıtlamaz. İki kanalı birden zorunlu kılma.
3. `POST Auth/login` gövdesinde **telefonla girişte de alan adı `email`**. Diğer alan `password`. `Auth.PhoneNotVerified` durumunda doğrulama ekranına dön. `value.userId`, `role`, `languageCode`, `expiration` ve token çiftini al. E-posta boş olabilir. `pendingBusinessApproval` kullanıcının işletmelerinden herhangi birini ilgilendirebilir.
4. `GET User/{id}` ile kendi profilini yükle. `PUT User/profile` için güncel modelden düzenlenebilir alanları doldur. `PUT User/language` sonrasında yerelleştirilmiş önbelleği yenile. `POST User/change-password` ve oturumlu `POST User/verify-email` (verificationCode) ayrı akışlardır. `GET User/email/{email}` yönetici aramasıdır. `POST User/delete-account` güncel parola gerektirir, silinmemiş işletme sahipliği engel olabilir.
5. Korunan istekte 401 alınırsa tüm eşzamanlı istekler aynı `POST Auth/refresh-token` sonucunu beklesin. Gövdeye mevcut `accessToken` ve `refreshToken` birlikte girer. Yeni çifti güvenli depoya atomik yaz. Eski çiftin tekrar kullanımı oturumu iptal ettirebilir. Yenileme yanıtı kaybolursa eski token ile döngü kurma. Yenileme reddinde oturumu temizle. Giriş ve yenileme isteklerini bu mekanizma dışında tut. Eski token ile geç gelen 401 için önce depoda yeni çift olup olmadığına bak. Güvenle tekrarlanabilen isteği en fazla bir kez yeniden gönder.
6. Çıkışta cihaz kaydını kaldır, tokenları, hesap önbelleğini ve bekleyen istekleri temizle. Mobil controller'larda özel logout, unutulan parola sıfırlama veya oturumdan çalışan kimliği bulma ucu yok. `userId` değerini `employeeId` yerine koyma. Güvenilir çalışan bağlamı yoksa ilgili özelliği kapat ve eksik bağımlılığı bildir.

<a id="kesif"></a>
## 3. Müşteri keşfi → hizmet → çalışan

| Adım | İstek ve sonraki adımın girdisi |
|---|---|
| Konum | Kayıt öncesi `GET Autocomplete?type=city&q=...`. En az 3 karakter, limit 1–25, varsayılan 10. Alt seçimde `parentId` ver. Türler city, district, locality, neighborhood, businessCategory, serviceCategory. Sonuçtaki metin `id` yalnız konumlar için sayıya çevrilir. |
| Giriş sonrası adres | `GET Address/cities` → `districts/{cityId}` → `localities/{districtId}` → `neighborhoods/{localityId}`. Alternatif olarak `Address/districts/{districtId}/neighborhoods`. Üst seçim değişince alt seçimleri sil. |
| Kategori | `GET BusinessCategory` → `BusinessCategory/{id}/subcategories`. Hizmet için `ServiceCategory/tree` veya `flat`, gerekiyorsa yaprak ve dil filtresi. İşletme kategorisi ile hizmet kategorisinin UUID'lerini karıştırma. Kategori yazma işlemlerini müşteriye açma. |
| Arama | `GET Business/search` için konum ve `categoryId`, hizmet odaklı `GET Business/search-by-service` için `searchTerm`, `serviceSearchTerm`, `serviceCategoryId`, `businessCategoryId` kullan. Konumu açıkça geçir. `GET Service/search` da başlangıç olabilir. Önceki aramanın geç dönen yanıtını yok say. |
| İşletme | Seçilen `BusinessDto.id` → `GET Business/{id}`. Detay oturum ister. Adres nesnesini ve `phoneNumber.value`, `email.value` alanlarını liste metinlerinden ayrı modelle. |
| Hizmet | `GET Service/business/{businessId}?isActive=true` → `ServiceDto.id`. Gerekirse `GET Service/{id}`. `durationInMinutes` dakika cinsindendir. Bu DTO fiyat taşımıyor. `PublicPageServiceDto` içindeki `price` opsiyonel, süre `durationMinutes`. Bilinmeyen fiyatı sıfır gösterme. |
| Çalışan | `GET businesses/{businessId}/employees/available?serviceId={serviceId}` → `EmployeeDto.id`. Belirli an için `appointmentDate` ile birlikte hizmeti ver. Bu filtre tüm gün için uygunluk sorgusu değildir. Tam personel listesi ve `Service/{serviceId}/employees` yönetim içindir. |

İşletme değişirse hizmet, çalışan ve saati temizle. Hizmet değişirse çalışan ve saati, çalışan veya gün değişirse saati temizle. Oturum açılması gerekiyorsa seçimleri geçici koru ve dönüşte uygunluğu tekrar kontrol et.

<a id="rezervasyon"></a>
## 4. Müsait saat → randevu → doğrulama

### Zaman sözleşmesi

Randevu anını ISO 8601 UTC (`Z`) olarak taşı. İşletme saatini `Business:TimeZoneOffsetHours` belirler, varsayılan +03. Cihazın saat dilimi farklı olabilir. Çalışma saati gibi `TimeSpan` alanları yerel `HH:mm:ss` biçimindedir, UTC'ye kaydırma. Haftanın ilk enum değeri Pazar=0, Pazartesi=1. Takvim günü, saat ve mutlak an için ayrı modeller kullan.

1. Seçilen işletme, çalışan, hizmet ve işletme gününü temsil eden bir an ile `GET /api/Appointments/available-slots?businessId={B}&employeeId={E}&serviceId={S}&date=2027-01-06T09:00:00Z` çağır. Örnekte işletmede 6 Ocak saat 12.00. Günün başlangıcını cihazın yerel saatine göre üretme.
2. `value[]` içindeki `isAvailable=true` seçenekleri sun. Adım 15 dakika olabilir, süreyi `endTime` belirler. İzin, kapanış, molalar, hizmet süresi, tampon ve diğer randevular nedeniyle istemcide saat türetme. Geçmiş başlangıçları ele. Oluşturma ve taşıma doğrulamasında ileri tarih, yerel 06.00–23.59 aralığı ve beşin katı dakika kısıtını gözet. Gece çalışan işletmede listelenen her saatin kabul edileceğini varsayma.
3. Kullanıcı onayında `POST /api/Appointments` için bir UUID üret ve `Idempotency-Key` başlığına koy. Anahtarı **göndermeden önce** hesap ve değişmez gövde ile birlikte güvenli sakla. Aşağıdaki temsili değerleri gerçek seçimlerle değiştir. `userId` randevu alacak müşteridir, isteği yapanı sunucu JWT'den bulur. `appointmentDate` doğrudan seçilen `startTime` olmalıdır. Not en çok 500 karakterdir.

```json
{
  "userId": "11111111-1111-4111-8111-111111111111",
  "businessId": "22222222-2222-4222-8222-222222222222",
  "employeeId": "33333333-3333-4333-8333-333333333333",
  "serviceId": "44444444-4444-4444-8444-444444444444",
  "appointmentDate": "2027-01-06T09:00:00Z",
  "notes": "İlk ziyaret"
}
```

4. Başarıdaki `value` → `appointmentId` → `GET Appointments/{id}`. Oluşan kaydın gününü, müşterinin listesini ve müsaitliği yenile. Sadece yeni kaydın teyidi veya detay ekranı için detay isteği yap.
5. Yanıt kaybolduysa aynı hesap ve içerikte **aynı anahtarı** kullan. Sunucu aynı anahtarla gövdeyi karşılaştırmadan eski kimliği döndürebilir. Hizmet, saat, çalışan veya müşteri değiştiğinde önce önceki isteğin sonucunu netleştir, sonra yeni anahtar üret. Müsaitlik ekranı yer tutmaz. Çakışmada saati kaldır, listeyi yenile, kullanıcıya yeniden seçtir.
6. İşletme aktif ve onaylı, çalışan işletmeyle ve hizmetle ilişkili olmalıdır. Aynı işletmede iki aktif gelecek kaydı olan müşterinin yeni girişimi kara liste kuralını tetikleyebilir. Birden fazla işletmedeki kara liste kayıtları hesap kısıtına dönüşebilir. İş kuralı reddinde otomatik farklı saatler deneme.

<a id="ajanda"></a>
## 5. Gün, ay ve sayfalı ajanda

- İşletme sahibi veya yetkili yönetici için `GET /api/Appointments/business/{businessId}?employeeId={employeeId}&startDate=2027-01-05&endDate=2027-01-06&status=Confirmed&pageNumber=1&pageSize=20`. Tüm çalışanlar için `employeeId`, tüm durumlar için `status` parametresini çıkar. Çalışan filtresi sayfalamadan **önce** uygulanır. Tanınmayan durum metni filtreyi devre dışı bırakabileceğinden yalnız bilinen adları gönder.
- Müşteri için `GET Appointments/user/{userId}` kullan. Buraya çalışan filtresi ekleme. İşletme listesi için bir personel hesabına otomatik olarak işletme sahibi yetkisi tanıma.
- Başlangıç günün başından dahil, bitiş ertesi günün başından hariçtir. Saat kısmı kesilir. UTC+3 için 6 Ocak yerel günü UTC'de **5 Ocak 21.00 dahil – 6 Ocak 21.00 hariç** aralığıdır. Bu yüzden örnekte iki UTC günü istenir. Dönen kayıtları işletme saatine çevirip sadece 6 Ocak başlangıçlarını tut. Ay için de ilk gün ve sonraki ayın ilk gününü dönüştürüp kapsayan UTC günlerini iste. Saat içeren sorguyla sunucuda saat hassasiyetinde süzme bekleme.
- Sayfa 1'den başlar. Liste düz dizi, toplam sayı yok. Ham sayfa doluysa sonraki sayfaya geç, son sayfa tam doluysa ek boş sayfa normaldir. Yerel kırpma sonrası boş kalan bir sayfada durma. `id` ile tekilleştir, başlangıç ve kimlikle sırala. Değişen ajandada sayfalar kayabilir. Filtre değişince sayfa ve önceki yanıtları sıfırla.
- `employeeId` ile grupla, `employeeFullName` ve `employeeTitle` ile göster. Aynı ad iki kişiye ait olabilir. **15 kayıt tek sayfaya sığıyorsa çalışan ayrımı için 1 liste, 0 detay çağrısı** yeterli. Boş UUID gelirse sözleşme hatası olarak kaydet. Her satıra detay çağrısı ekleme.
- Geçmiş ekranı için `GET AppointmentHistory/appointment/{appointmentId}` veya yetkili işletme genelinde `GET AppointmentHistory/business/{businessId}` kullan. Geçmişteki sayısal eski/yeni durumları liste DTO'sunun metin durumuyla doğrudan karşılaştırma.

### Randevu durumuna göre eylem

Aşağıdaki yollar `POST /api/Appointments/` altında. Başarıdan sonra detay ve etkilenen listeleri yenile. Yeniden planlamada önceki ve yeni çalışanın her iki gününü de güncelle.

| İşlem | Kim ve ne zaman | Gövde ve beklenen durum |
|---|---|---|
| `confirm` | Sahip/yönetici, Pending | `appointmentId, businessId` → Confirmed |
| `complete` | Sahip/yönetici, Confirmed ve başlangıç gelmiş | `appointmentId, businessId` → Completed |
| `cancel` | Pending/Confirmed, başlamadan önce | `appointmentId, reason` (en çok 500) → Cancelled |
| `reschedule` | Pending/Confirmed, yeni müsaitlik alındıktan sonra | `appointmentId, newAppointmentDate` ve değişiyorsa `newEmployeeId` → Pending. Yeniden onay gerekebilir. |
| `no-show` | Sahip veya atanmış çalışan, başlangıçtan sonra Pending/Confirmed | `appointmentId` → NoShow |

Müşterinin iptal ve taşıma ekranında **eski başlangıca** en az iki saat kalmalı. Sahip ve atanmış çalışan için müşteri süresi istisnasını diğer rollere yayma. Completed, Cancelled ve NoShow üzerinde yeni eylem sunma. Enum'da Rescheduled bulunması, taşıma sonucunun bu olacağı anlamına gelmez. Zaman geçince cihazda kendiliğinden tamamlandı yazma.

**Değerlendirme ve favori.** Tamamlanan kendi kaydından `POST Review` için `businessId, appointmentId, rating, comment` al. DTO'da nullable görünen randevu kimliğini mutlaka geçir. Puan 1–5, yorum 10–500 karakter. `Review/user/{userId}` ve `Review/business/{businessId}` listelerini ekleme, `PUT Review` veya `DELETE Review/{id}` sonrası yenile. Gizleme ve gösterme moderasyon işlemleridir. Favori ekranı `GET Favorite/user/{userId}`, tek kayıt `GET Favorite/check?userId={U}&businessId={B}` kullanır. `POST Favorite` ve `DELETE Favorite` gövdesi `businessId` içerir.

<a id="isletme"></a>
## 6. İşletme sahibi için ilk kurulum

1. `GET Business/owner/{ownerId}` ile giriş yapan sahibin tüm sayfalarını getir. Birden çok işletme varsa **ilkini otomatik seçme**. Adres ve isimle seçtir. Son seçimi hesap bazında sakla ve her girişte sahipliğini doğrula. İşletme değişince eski istekleri iptal et. Ajanda, personel, rapor, kasa ve abonelik verisini yeni bağlamda yükle.
2. Yeni işletme için konum ve kategori seçimlerini, `GET Subscription/plans` sonuçlarını hazırla. `POST Business` gövdesinde `name, businessType, address` ile `phoneNumber` ve `email` için ayrı `{"value":"..."}` nesneleri kullan. `workingHours` haftalık dizi, `ownerWorksWithBusinessHours` sahibin takvim tercihi. `ownerId` sunucudan gelir. `planId` ile kurulum deneme aboneliği başlatabilir. Sahip için oluşan çalışanı ve limit hesabını yeniden listeden doğrula. Aynı kişiyi ikinci kez ekleme.
3. Dönen işletme kimliğiyle sahip listesini ve `Subscription/me` sonucunu yenile. Aktiflik ve onayı işletme bazında denetle. `GET Business/{id}` aktif/onaylı görünürlüğüne takılırsa kayıt oluşturmayı tekrarlama. Düzenleme `PUT Business`. `deactivate` kapanış talebi, `cancel-closure` talebi geri alma, `activate` tekrar etkinleştirme için kullanılır. Her işlemden sonra sunucu durumunu oku.
4. Haftalık çalışma günlerini ayarla. `POST Service` için `businessId, serviceCategoryId, name, durationInMinutes, currency` kullan. Ad 2–100 karakter, süre 5–480 dakika ve beşin katı, örnek para birimi TRY. Fiyat gönderildiyse pozitif olmalı. Dönen kimliği koru. `PUT Service` ve `Service/{id}/activate` veya `deactivate` sonrasında hizmetleri ve saatleri yenile.
5. `GET businesses/{businessId}/employees` ile kadroyu kontrol et. `POST businesses/{businessId}/employees` için ad, soyad, telefon ve isteğe bağlı saatleri ver. `createAccount=true` ise `accountEmail` ve `password` hazır olmalı. Düzenlemede aynı yolun `/{employeeId}` son ekine PUT gönder.
6. `GET employees/{id}/account` → bağlantı yoksa POST, varsa PUT, bağlantıyı kaldırmak için DELETE. Hesap bağlantısındaki çalışan kimliğini kullanıcı kimliği gibi kullanma. `GET employees/{id}/permissions` ile etkin izinleri al. `PUT businesses/{businessId}/employees/{employeeId}/permissions` sonrası tekrar oku. Null izinleri koşulsuz false'a dönüştürme.
7. `POST employees/{id}/deactivate` gövdesinde `businessId` ve varsa gerekçe ver. `downgradeSuggested` ile `suggestedPlan` öneridir. Onaysız plan değiştirme. `activate` rotası mevcut olsa da `EMPLOYEE_REACTIVATION_NOT_ALLOWED` ile 409 dönebilir. Yeniden işe alımda yeni çalışan kimliği aç ve ilişkilerini kur. Geçmiş randevuları eski kimlikle koru.

### Hizmet atamasında iki yön farklı davranır

| Amaç | İşlem |
|---|---|
| Hizmete yeni çalışan ekle | `GET Service/{serviceId}/employees` → `POST Service/{serviceId}/employees` gövdesi `{"employeeIds":["..."]}`. Var olanları korur. |
| Tek ilişkiyi kaldır | `DELETE Service/{serviceId}/employees/{employeeId}`. Çalışanı kadrodan silmez. |
| Çalışanın tüm hizmetlerini düzenle | `GET employees/{employeeId}/services` → mevcut seçimleri yükle → kullanıcı farkı onaylasın → `PUT employees/{employeeId}/services` gövdesi `{"serviceIds":["..."]}`. **Tam listeyi değiştirir. Boş dizi tüm atamaları kaldırır.** Okuma başarısızsa kaydetmeyi kapat. |

Bu iki atama gövdesine fazladan alan ekleme. Sonrasında iki yönü ve müşteri tarafındaki `available` listesini yenile. Eski tekil `Employee` yolları sadece katalogdaki üç uyumluluk satırı içindir. Yeni entegrasyonda çoğul yolları kullan.

<a id="takvim"></a>
## 7. Haftalık takvim, özel saat, izin ve kapanış

| Katman | Okuma → yazma → kontrol |
|---|---|
| İşletme haftası | `GET WorkingHour/business/{businessId}` veya sonuna `/day/{day}` → yeni gün için `POST WorkingHour`, değişiklik için `PUT WorkingHour`. `POST WorkingHour/{id}/close` veya `open` ve `DELETE WorkingHour/{id}` gövdesinde `businessId` gönder. `id` çalışma saati kaydıdır. |
| Çalışan haftası | `GET employees/{id}/working-hours` → mevcut haftayı düzenle → aynı yola PUT. JSON kökü doğrudan dizidir. Açık günlerde başlangıç, bitiş ve varsa iki mola sınırını birlikte gönder. |
| İzin | `GET employees/{employeeId}/leaves` → POST ile talep oluştur → `/{leaveId}` ile detay, PUT veya DELETE. Karar için `/{leaveId}/approve`, `reject` veya `cancel` son ekine POST. İptal ile fiziksel silme eylemlerini ayır. |
| Tarihe özel çalışma | `GET employees/{employeeId}/special-working-hours` → POST → dönen kimlikle PUT veya DELETE. Yönetici `GET businesses/{businessId}/special-working-hours` ile talepleri görür, `POST businesses/{businessId}/employees/{employeeId}/special-working-hours/{specialWorkingHourId}/approve` ya da `reject` ile karar verir. Ret gerekçesini ilgili gövdede taşı. |
| İşletme kapanışı | `GET business-special-closures/business/{businessId}?fromDate=...&toDate=...` → `POST business-special-closures`. Tarih aralığı, `isFullDay` ve kısmi günse başlangıç/bitiş saatlerini ver. `/{id}` ile PUT veya DELETE. |

**Özel saat görünmesine rağmen yer açılamıyorsa** önce işletme kapanışlarını, haftalık kapalı günü ve onaylı izinleri incele. Çalışan için o tarihte onaylı özel saat, normal çalışan haftası ve işletme saatlerini sırayla kontrol et. Mola ve hizmet süresini değerlendir. Bekleyen talep onay sayılmaz. İzin durumunda 2 iptal, 3 ret iken özel saat onay durumunda 2 rettir. Ayrı enum kullan. Her değişiklikte ilgili takvim ve `available-slots` sonuçlarını tekrar al. Mevcut randevuların otomatik iptal edildiğini varsayma.

<a id="abonelik"></a>
## 8. Abonelik ve ücretli işlem kararı

1. İşletme seçilince `GET Subscription/me?businessId={B}` ile `GET Subscription/plans?billingPeriod=0` bağımsız okunabilir. 0 aylık, 1 yıllık. Özet başarılı fakat `null` olabilir. Ödeme teklifi için `planId`, dönem, `grossAmount`, `currency` ve `maxEmployeeCount` kullan. `priceId` plan kimliği değildir.
2. **Yeni alım** için `POST Subscription/purchase` alanları `businessId, planId, billingPeriod, useTrial`. **`useTrial=true` ücretsiz işlem garantisi vermez.** Önceki abonelik geçmişi varsa ücretli işlem oluşabilir. Özetin boş olması ilk denemeye uygunluk kanıtı değildir. Kullanıcı yalnız ücretsiz denemeye izin verdiyse ve ücretsiz işlem garanti edilemiyorsa isteği gönderme. Ücretli olasılık için tutar ve dönemle açık onay al. Sonucu `startedTrial`, `subscription` ve varsa `payment` alanlarından belirle.
3. **Mevcut plan** için `POST Subscription/me/change-plan` ile `businessId, planId, billingPeriod` gönder. Hedef plan farklı olmalı. Aktif çalışan sayısını kontrol et. Aylık düşüş dönem sonuna planlanabilir, yükseltme hemen uygulanabilir, yıllık değişimde kredi hesabı olabilir. `isScheduled`, `effectiveAt`, `chargeAmount`, `creditApplied` ve `subscription` sonucuna göre ekranı kur. Gelecekteki planı şimdiden aktif gösterme.
4. **İptal** için `POST Subscription/me/cancel` ile `businessId` gönder. `cancelEffectiveAt`, `hasAccess` ve `autoRenew` alanlarını tekrar oku. İptal ve para iadesi ayrı işlemler.
5. **Ödemeler** için `GET Subscription/me/payments?businessId={B}&page=1&pageSize=50` kullan. `fromDate/toDate` isteğe bağlı. Burada `pageNumber` kullanılmaz. `value.items`, `totalCount` ve `hasMore` ile ilerle. `POST Subscription/me/refund` için işletme ve ilgili abonelik/ödeme kimliklerini geçir. Yıllık kullanılmamış tam aylar üzerinden hesap yapılabilir. Aylık plan için iade sözü verme. Sonuçtaki `refundPaymentId` ve `refundAmount` ile geçmişi yenile.
6. `EMPLOYEE_LIMIT_EXCEEDED` veya `PLAN_EMPLOYEE_LIMIT_EXCEEDED` durumunda kadro ve paket sınırını göster. `PROVIDER_NOT_CONFIGURED` sunucu yapılandırması gerektirir. Test ortamındaki `SIM-` kaydını gerçek tahsilat kanıtı kabul etme. `Subscription/plan`, `assign` ve `override` yönetici işlemleridir.

<a id="yan"></a>
## 9. Diğer ekranların istek zincirleri

Aşağıda aksi belirtilmedikçe yazmalar POST, okumalar GET. Ek A'da tam yollar ve her istek için ayrı erişim koşulları bulunur.

### Bildirim, izin ve müşteri ilişkileri

- **Cihaz** — Giriş ve bildirim izni sonrası `Notification/user/{userId}/device-token` ile `token` ve `platform` (Android 0, iOS 1) kaydet. FCM tokenı değişince kaydı güncelle. Çıkıştan önce aynı yola DELETE ve `token` gövdesi gönder. Cihaz kaydı iletişim izni yerine geçmez.
- **Gelen kutusu** — `Notification/user/{userId}` ve `/unread` paralel alınabilir. Detay `Notification/{id}` → `/{id}/mark-as-read`. Toplu işlem `Notification/user/{userId}/mark-all-as-read` için `{}` gönder, sonuç etkilenen kayıt sayısıdır. Silme ve okuma sonrasında okunmamışları yenile. `actionUrl` değerini yalnız izin verilen uygulama rotalarına eşle.
- **İletişim izni** — `Consent/set` ile işletme, müşteri, kanal, amaç, kaynak ve izin kararını kaydet. Gönderim öncesi `Consent/can-contact` sorgusunda aynı dört bağlamı kullan. Pazarlamada olumlu izin yoksa gönderme.
- **Yeniden iletişim** — `Reengagement/rule` → `Reengagement/candidates/{businessId}` → adayın `customerId, serviceId, ruleId` alanlarıyla izin kontrolü → gerçekleşen bildirimden sonra `Reengagement/mark-notified`. Bu son adım gönderim kaydıdır. Aday listesi tek başına gönderim onayı vermez.
- **Kara liste** — `Blacklist/business/{businessId}` ile kayıtları oku. `Blacklist` ile hedef `userId, businessId, reason` gönder. `Blacklist/{id}/remove` yolunda kara liste kaydı kimliğini, gövdede `businessId` ve gerekçeyi kullan. Geçmiş için `includeRemoved=true`.

### Bekleme listesi ve paket hakkı

1. `Waitlist/join` ile işletme, müşteri, hizmet, en erken tarih ve varsa son tarih/çalışan tercihini gönder. Dönen `entryId` değerini iptal için koru. `Waitlist/cancel` bu kimliği ister.
2. Boşluk açıldığında yetkili akış `Waitlist/offers` için `businessId, serviceId, slotStart, maxOffers` gönderir. Sayı pozitif olmalı. Sonuç teklif kimlikleri dizisidir. Teklif süresi 10 dakikadır. Mobilde teklifleri listeleyen bir GET yok. Teklif kimliği ve ilişkili bağlam sağlanmıyorsa tahmin etme.
3. `Waitlist/accept` yalnız `offerId` alır. **Kabul randevu oluşturmaz.** Müsaitliği kontrol et, müşterinin onayını al, bölüm 4'teki oluşturma akışını tamamla. Kabul sonucunu `appointmentId` gibi kullanma.
4. `Package/create` → `servicePackageId` → `Package/purchase` ile bu kimlik ve `customerId` → `customerPackageId` → `Package/{customerPackageId}/balance`. Paket tanımı ve müşterinin satın aldığı hak farklı kimliklerdir.
5. Pending/Confirmed randevuya `Package/reserve` ile `customerPackageId, serviceId, appointmentId` gönder. Completed sonrasında aynı alanlarla `Package/consume` kullan. Rezervasyonu serbest bırakmak için `Package/release` gövdesine `appointmentId` koy. Her işlemde bakiyeyi yenile. İkinci istek başarısızsa ilk başarılı işlemi yeniden çalıştırma.

### Kasa, satış, stok ve komisyon

| Sıra | Bağımlılık ve kritik karar |
|---|---|
| 1. Kasa | `Cash/register` → `cashRegisterId` → `Cash/open` ve `openingCash` → `cashSessionId`. Manuel giriş/çıkış `Cash/movement` için oturum kimliği gerekir. Kasa tanımını etkinleştirmek oturum açmaz. |
| 2. Satış | `Sale/create` için `businessId`, dolu `lines` ve `payments` dizileri ver. Her satırda hizmet/ürün, çalışan, miktar, fiyat ve varsa indirim/vergi yer alır. Ödeme pozitif ve toplamı aşmayacak şekilde olmalı. Bağlı randevu tamamlanmış olmalı. Açık kasa ile ilişkilendirilen nakit satışı yeniden manuel hareket olarak girme. |
| 3. İade | `Sale/create` sonucu `saleId`. `Sale/refund` ise `paymentId, amount, reason` ister. Mobil satış ödeme listesi yok. Güvenilir ödeme kimliği yoksa iadeyi başlatma. Abonelik ödeme kimliğini burada kullanma. Nakit iadede açık oturumu kontrol et. |
| 4. Stok | `Product` → `productId` → `Product/stock-movement` ile hareket kaydet. `Product/service-material` ile hizmete birim ve tüketim bağla. `Product/consume` için `businessId, appointmentId, materials` kullan. Sonuç adet. `Product/low-stock/{businessId}` ile kritik stokları yenile. |
| 5. Komisyon | `Commission/rule` ile tarih ve hesaplama koşullarını belirle. `Commission/accrue` için çalışan, matrah ve ilgili hizmet/ürün veya satış satırı bilgilerini kullan. Dönen `accrualId` ile gerekirse `Commission/reverse` çağır. Satış kimliğini satış satırı yerine kullanma. |
| 6. Kapanış | `Sale/daily-summary?businessId={B}&date={D}` ile gün özetini oku. `Cash/close` için `cashSessionId, countedCash` gönder. Sonucu ve `Report/dashboard?businessId={B}&date={D}` verisini yenile. |

Bu satırlar ilişkili iş adımlarını gösterir. Her satışta stok, komisyon ve paket isteklerini otomatik zincirleme. Önce ilgili işlem gerçekten gerekli mi ve daha önce kaydedilmiş mi kontrol et. Kasa ve satış kimliklerinin tekrar okunamadığı durumlarda uygulama yeniden başlatılınca rastgele yeni kasa açma.

### Yayın, kampanya ve içe aktarma

- `PublicPage/publish` ile `businessId, slug, isPublished` ve varsa tema ayarını gönder. `PublicPage/by-slug/{slug}` ile yayını doğrula. `PublicPage/tracking/event` için slug veya izleme kodu ile olay türünü taşı. Randevu kimliğini ancak oluşturma sonrası bağla. `PublicPage/stats/{businessId}` istatistiklerini yenile. İzleme hatası rezervasyonu durdurmasın.
- `Campaign/create` → `campaignId` → `Campaign/spend`. Gerçek randevu oluşunca `Campaign/attribute` ile kaynağı bağla. `Campaign/roi/{campaignId}?fromDate=...&toDate=...` ile ölç. Harcama ve ilişkilendirme birbirinden bağımsızdır.
- `Import/create` gövdesinde `businessId, sourceSystem, fileName, csvContent` gönder. Dosya içeriği JSON metnidir. `Import/execute` içindeki `columnMapping` de JSON kodlanmış **metin** olmalı. Örnek aşağıda. `Import/result/{importJobId}` ile satır sonuçlarını al. Başarısız ve atlanan satırları ayrı göster. Kısmi başarıda dosyanın tamamını tekrar gönderme.

```json
{
  "importJobId": "55555555-5555-4555-8555-555555555555",
  "columnMapping": "{\"0\":\"Phone\"}"
}
```

<a id="test"></a>
## 10. Mobil uygulamayı teslim etmeden önce

Aşağıdaki senaryolar kabul testidir. Bunları doğrulanmış canlı sonuç olarak raporlama. Test ortamında sahte verilerle çalış. Her ekran için kullanılan uçları, gerekli rolü, önceki adımdan gelen kimlikleri ve başarı sonrası yenilenen verileri teslim notuna yaz.

| Senaryo | Geçme koşulu |
|---|---|
| Telefonla kayıt, sıfırla başlayan OTP ve e-postasız giriş | Kod bozulmaz, login alanı `email` olur, profil açılır. |
| Aynı anda beş 401 | Tek yenileme yapılır, eski çift tekrar kullanılmaz. |
| İki işletmesi olan sahip | İşletme değişiminden sonra eski işletmenin geç gelen yanıtı yeni ekranı değiştirmez. |
| Hizmet değişimi, aynı adlı iki çalışan | Eski saat temizlenir, gruplama UUID ile yapılır. |
| 15 randevu, sayfa boyutu 20 | Tek liste isteği, çalışan bilgisi için sıfır detay. Sözleşme testinde seçilen örnek satırın kimliği detayla aynıdır. |
| Çalışan filtresi ve ikinci sayfa | Her satır seçilen çalışana ait. Filtre kaldırıldığında tüm çalışanlar geri gelir. |
| Ay sonu, gece yarısı, farklı cihaz saat dilimi | Yerel gün kaybı ve mükerrer kayıt yok. |
| Onay bekleyen özel saat, izin, kapanış, mola | İstemci sunucunun sunmadığı saati üretmez. |
| Aynı saate iki müşteri, kaybolan oluşturma yanıtı | Çakışan müşteri yeniden seçim yapar, aynı niyetin tekrarında anahtar korunur. |
| Taşıma ve iptal sınırı | Eski ve yeni takvim yenilenir, iki saat kuralı ve yeni durum sunucuyla uyumludur. |
| Atama listesi GET hatası | Boş PUT gönderilmez, mevcut hizmetler korunur. |
| Deneme geçmişi, yetersiz plan, planlı düşüş | Açık ücret onayı olmadan ödeme yok. Plan yürürlük tarihinden önce değişmiş görünmez. |
| Teklif kabulü, paket rezervasyonu hatası, satış iadesi | Kabul randevu sayılmaz, mevcut randevu ikinci kez açılmaz, ödeme kimliği olmadan iade yok. |
| Boş 403, doğrulama sözlüğü, 429, hatalı liste şekli | Uygulama çökmez, kullanıcıya doğru geri dönüş ve gerekirse takip kimliği gösterilir. |

<a id="uclar"></a>
## Ek A. Yöntem, yol ve bağımlılık kataloğu

`{...}` yol parametresidir. Sorgu sütunundaki `Başlık` HTTP başlığına gider. `—` ilgili bölümde parametre olmadığını gösterir. Gövde tipi tanımlıysa Ek B'deki alanlardan **Sunucu atar** sütunundakileri çıkar. Bu alanlar çoğunlukla JWT, URL veya başlıktan gelir. Kalan alan yoksa ve gövde bekleniyorsa `{}` gönder. Dizi tipi varsa doğrudan dizi gönder. `value` sütunu başarı zarfının iç tipidir. Kaynak bağlantıları depo içinde belgenin bulunduğu dizine göredir.

### Address

[Controller](../Rezervise.Api.Mobil/Controllers/AddressController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/Address/cities` [İşleyici](../Rezervise.Application/Features/Cities/Queries/GetAll/GetCitiesQueryHandler.cs) | JWT | `onlyActive bool? = null` | — | `List<CityDto>` | — |
| `GET /api/Address/districts/{cityId}` [İşleyici](../Rezervise.Application/Features/Districts/Queries/GetByCity/GetDistrictsByCityQueryHandler.cs) | JWT | `onlyActive bool? = null` | — | `List<DistrictDto>` | — |
| `GET /api/Address/localities/{districtId}` [İşleyici](../Rezervise.Application/Features/Localities/Queries/GetByDistrict/GetLocalitiesByDistrictQueryHandler.cs) | JWT | `onlyActive bool? = null` | — | `List<LocalityDto>` | — |
| `GET /api/Address/districts/{districtId}/neighborhoods` [İşleyici](../Rezervise.Application/Features/Neighborhoods/Queries/GetByDistrict/GetNeighborhoodsByDistrictQueryHandler.cs) | JWT | `onlyActive bool? = null` | — | `List<NeighborhoodDto>` | — |
| `GET /api/Address/neighborhoods/{localityId}` [İşleyici](../Rezervise.Application/Features/Neighborhoods/Queries/GetByLocality/GetNeighborhoodsByLocalityQueryHandler.cs) | JWT | `onlyActive bool? = null` | — | `List<NeighborhoodDto>` | — |

### AppointmentHistory

[Controller](../Rezervise.Api.Mobil/Controllers/AppointmentHistoryController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/AppointmentHistory/appointment/{appointmentId}` [İşleyici](../Rezervise.Application/Features/AppointmentHistories/Queries/GetByAppointment/GetAppointmentHistoryByAppointmentQueryHandler.cs) | JWT | — | — | `List<AppointmentHistoryDto>` | — |
| `GET /api/AppointmentHistory/business/{businessId}` [İşleyici](../Rezervise.Application/Features/AppointmentHistories/Queries/GetByBusiness/GetAppointmentHistoryByBusinessQueryHandler.cs) | BusinessOwner,Admin,SuperAdmin | `startDate DateTime? = null`, `endDate DateTime? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<AppointmentHistoryDto>` | — |

### Appointments

[Controller](../Rezervise.Api.Mobil/Controllers/AppointmentsController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Appointments` [İşleyici](../Rezervise.Application/Features/Appointments/Commands/CreateAppointment/CreateAppointmentCommandHandler.cs) | JWT | `Başlık Idempotency-Key string? = null` | `CreateAppointmentCommand` | `Guid` | idempotencyKey, requesterId |
| `POST /api/Appointments/cancel` [İşleyici](../Rezervise.Application/Features/Appointments/Commands/CancelAppointment/CancelAppointmentCommandHandler.cs) | JWT | — | `CancelAppointmentCommand` | `Guid` | userId |
| `POST /api/Appointments/no-show` [İşleyici](../Rezervise.Application/Features/Appointments/Commands/MarkAppointmentNoShow/MarkAppointmentNoShowCommandHandler.cs) | JWT | — | `MarkAppointmentNoShowCommand` | `Guid` | userId |
| `POST /api/Appointments/confirm` [İşleyici](../Rezervise.Application/Features/Appointments/Commands/ConfirmAppointment/ConfirmAppointmentCommandHandler.cs) | JWT | — | `ConfirmAppointmentCommand` | `Guid` | — |
| `POST /api/Appointments/complete` [İşleyici](../Rezervise.Application/Features/Appointments/Commands/CompleteAppointment/CompleteAppointmentCommandHandler.cs) | JWT | — | `CompleteAppointmentCommand` | `Guid` | — |
| `POST /api/Appointments/reschedule` [İşleyici](../Rezervise.Application/Features/Appointments/Commands/RescheduleAppointment/RescheduleAppointmentCommandHandler.cs) | JWT | — | `RescheduleAppointmentCommand` | `Guid` | userId |
| `GET /api/Appointments/{id}` [İşleyici](../Rezervise.Application/Features/Appointments/Queries/GetAppointmentById/GetAppointmentByIdQueryHandler.cs) | JWT | — | — | `AppointmentDto` | — |
| `GET /api/Appointments/business/{businessId}` [İşleyici](../Rezervise.Application/Features/Appointments/Queries/GetAppointmentsByBusiness/GetAppointmentsByBusinessQueryHandler.cs) | JWT | `employeeId Guid? = null`, `startDate DateTime? = null`, `endDate DateTime? = null`, `status string? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<AppointmentDto>` | — |
| `GET /api/Appointments/user/{userId}` [İşleyici](../Rezervise.Application/Features/Appointments/Queries/GetAppointmentsByUser/GetAppointmentsByUserQueryHandler.cs) | JWT | `startDate DateTime? = null`, `endDate DateTime? = null`, `status string? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<AppointmentDto>` | — |
| `GET /api/Appointments/available-slots` [İşleyici](../Rezervise.Application/Features/Appointments/Queries/GetAvailableSlots/GetAvailableSlotsQueryHandler.cs) | Açık | `businessId Guid`, `employeeId Guid`, `serviceId Guid`, `date DateTime` | — | `List<AvailableSlotDto>` | — |

### Auth

[Controller](../Rezervise.Api.Mobil/Controllers/AuthController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Auth/register` [İşleyici](../Rezervise.Application/Features/Users/Commands/RegisterUser/RegisterUserCommandHandler.cs) | Açık | — | `RegisterUserCommand` | `Guid` | — |
| `POST /api/Auth/login` [İşleyici](../Rezervise.Application/Features/Users/Commands/Login/LoginCommandHandler.cs) | Açık | — | `LoginCommand` | `LoginResponse` | — |
| `POST /api/Auth/refresh-token` [İşleyici](../Rezervise.Application/Features/Users/Commands/RefreshToken/RefreshTokenCommandHandler.cs) | Açık | — | `RefreshTokenCommand` | `RefreshTokenResponse` | — |
| `GET /api/Auth/verify-email` [İşleyici](../Rezervise.Application/Features/Users/Commands/VerifyEmailToken/VerifyEmailTokenCommandHandler.cs) | Açık | `token string` | — | `bool` | — |
| `POST /api/Auth/verify-email` [İşleyici](../Rezervise.Application/Features/Users/Commands/VerifyEmailToken/VerifyEmailTokenCommandHandler.cs) | Açık | — | `VerifyEmailTokenCommand` | `bool` | — |
| `POST /api/Auth/resend-verification` [İşleyici](../Rezervise.Application/Features/Users/Commands/ResendVerificationEmail/ResendVerificationEmailCommandHandler.cs) | Açık | — | `ResendVerificationEmailCommand` | `bool` | — |
| `POST /api/Auth/verify-phone` [İşleyici](../Rezervise.Application/Features/Users/Commands/VerifyPhoneOtp/VerifyPhoneOtpCommandHandler.cs) | Açık | — | `VerifyPhoneOtpCommand` | `Guid` | — |
| `POST /api/Auth/resend-phone-code` [İşleyici](../Rezervise.Application/Features/Users/Commands/ResendPhoneOtp/ResendPhoneOtpCommand.cs) | Açık | — | `ResendPhoneOtpCommand` | `bool` | — |

### Autocomplete

[Controller](../Rezervise.Api.Mobil/Controllers/AutocompleteController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/Autocomplete` [İşleyici](../Rezervise.Application/Features/Autocomplete/Queries/Search/AutocompleteQueryHandler.cs) | Açık | `type string`, `q string`, `parentId string? = null`, `limit int = 10` | — | `List<AutocompleteItemDto>` | — |

### Blacklist

[Controller](../Rezervise.Api.Mobil/Controllers/BlacklistController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Blacklist` [İşleyici](../Rezervise.Application/Features/Blacklists/Commands/AddToBlacklist/AddToBlacklistCommandHandler.cs) | JWT | — | `AddToBlacklistCommand` | `Guid` | requesterId |
| `GET /api/Blacklist/business/{businessId}` [İşleyici](../Rezervise.Application/Features/Blacklists/Queries/GetBlacklistedUsers/GetBlacklistedUsersQueryHandler.cs) | JWT | `includeRemoved bool = false`, `pageNumber int = 1`, `pageSize int = 20` | — | `List<BlacklistEntryDto>` | — |
| `POST /api/Blacklist/{id}/remove` [İşleyici](../Rezervise.Application/Features/Blacklists/Commands/RemoveFromBlacklist/RemoveFromBlacklistCommandHandler.cs) | JWT | — | `RemoveFromBlacklistCommand` | `Guid` | blacklistEntryId, requesterId |

### BusinessCategory

[Controller](../Rezervise.Api.Mobil/Controllers/BusinessCategoryController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/BusinessCategory` [İşleyici](../Rezervise.Application/Features/BusinessCategories/Queries/GetAll/GetAllCategoriesQueryHandler.cs) | Açık | `onlyActive bool? = null` | — | `List<BusinessCategoryDto>` | — |
| `GET /api/BusinessCategory/{id}` [İşleyici](../Rezervise.Application/Features/BusinessCategories/Queries/GetById/GetCategoryByIdQueryHandler.cs) | Açık | — | — | `BusinessCategoryDto` | — |
| `GET /api/BusinessCategory/{id}/subcategories` [İşleyici](../Rezervise.Application/Features/BusinessCategories/Queries/GetSubCategories/GetSubCategoriesQueryHandler.cs) | Açık | — | — | `List<BusinessCategoryDto>` | — |
| `POST /api/BusinessCategory` [İşleyici](../Rezervise.Application/Features/BusinessCategories/Commands/CreateCategory/CreateCategoryCommandHandler.cs) | Admin, SuperAdmin | — | `CreateCategoryCommand` | `Guid` | — |
| `PUT /api/BusinessCategory` [İşleyici](../Rezervise.Application/Features/BusinessCategories/Commands/UpdateCategory/UpdateCategoryCommandHandler.cs) | Admin, SuperAdmin | — | `UpdateCategoryCommand` | `Guid` | — |
| `DELETE /api/BusinessCategory/{id}` [İşleyici](../Rezervise.Application/Features/BusinessCategories/Commands/DeleteCategory/DeleteCategoryCommandHandler.cs) | Admin, SuperAdmin | — | `DeleteCategoryCommand` | `Guid` | categoryId |

### Business

[Controller](../Rezervise.Api.Mobil/Controllers/BusinessController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Business` [İşleyici](../Rezervise.Application/Features/Businesses/Commands/CreateBusiness/CreateBusinessCommandHandler.cs) | JWT | — | `CreateBusinessCommand` | `Guid` | ownerId |
| `PUT /api/Business` [İşleyici](../Rezervise.Application/Features/Businesses/Commands/UpdateBusiness/UpdateBusinessCommandHandler.cs) | JWT | — | `UpdateBusinessCommand` | `Guid` | ownerId |
| `POST /api/Business/{id}/activate` [İşleyici](../Rezervise.Application/Features/Businesses/Commands/ActivateBusiness/ActivateBusinessCommandHandler.cs) | JWT | — | `ActivateBusinessCommand` | `Guid` | activatedBy, businessId, ownerId |
| `POST /api/Business/{id}/deactivate` [İşleyici](../Rezervise.Application/Features/Businesses/Commands/DeactivateBusiness/DeactivateBusinessCommandHandler.cs) | JWT | — | `DeactivateBusinessCommand` | `Guid` | businessId, deactivatedBy, ownerId |
| `POST /api/Business/{id}/cancel-closure` [İşleyici](../Rezervise.Application/Features/Businesses/Commands/CancelClosureRequest/CancelClosureRequestCommandHandler.cs) | JWT | — | `CancelClosureRequestCommand?` | `Guid` | businessId, cancelledBy, ownerId |
| `GET /api/Business/{id}` [İşleyici](../Rezervise.Application/Features/Businesses/Queries/GetBusinessById/GetBusinessByIdQueryHandler.cs) | JWT | — | — | `BusinessDetailDto` | — |
| `GET /api/Business/owner/{ownerId}` [İşleyici](../Rezervise.Application/Features/Businesses/Queries/GetBusinessesByOwner/GetBusinessesByOwnerQueryHandler.cs) | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<BusinessDto>` | — |
| `GET /api/Business/search` [İşleyici](../Rezervise.Application/Features/Businesses/Queries/SearchBusinesses/SearchBusinessesQueryHandler.cs) | Açık | `categoryId Guid? = null`, `city string? = null`, `cityId int? = null`, `districtId int? = null`, `localityId int? = null`, `neighborhoodId int? = null`, `pageNumber int = 1`, `pageSize int = 20` | — | `List<BusinessDto>` | — |
| `GET /api/Business/search-by-service` [İşleyici](../Rezervise.Application/Features/Businesses/Queries/SearchBusinessesByService/SearchBusinessesByServiceQueryHandler.cs) | Açık | `searchTerm string? = null`, `serviceCategoryId Guid? = null`, `serviceSearchTerm string? = null`, `businessCategoryId Guid? = null`, `cityId int? = null`, `districtId int? = null`, `localityId int? = null`, `neighborhoodId int? = null`, `pageNumber int = 1`, `pageSize int = 20` | — | `List<BusinessDto>` | — |

### BusinessEmployees

[Controller](../Rezervise.Api.Mobil/Controllers/BusinessEmployeesController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/businesses/{businessId}/employees` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetEmployeesByBusiness/GetEmployeesByBusinessQueryHandler.cs) | JWT | `isActive bool? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<EmployeeDto>` | — |
| `GET /api/businesses/{businessId}/employees/available` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetAvailableEmployees/GetAvailableEmployeesQueryHandler.cs) | JWT | `serviceId Guid? = null`, `appointmentDate DateTime? = null` | — | `List<EmployeeDto>` | — |
| `GET /api/Employee/business/{businessId}/available` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetAvailableEmployees/GetAvailableEmployeesQueryHandler.cs) | JWT | `serviceId Guid? = null`, `appointmentDate DateTime? = null` | — | `List<EmployeeDto>` | — |
| `POST /api/businesses/{businessId}/employees` [İşleyici](../Rezervise.Application/Features/Employees/Commands/CreateEmployee/CreateEmployeeCommandHandler.cs) | JWT | — | `CreateEmployeeCommand` | `Guid` | businessId, ownerId |
| `PUT /api/businesses/{businessId}/employees/{employeeId}` [İşleyici](../Rezervise.Application/Features/Employees/Commands/UpdateEmployee/UpdateEmployeeCommandHandler.cs) | JWT | — | `UpdateEmployeeCommand` | `Guid` | businessId, employeeId, ownerId |
| `PUT /api/businesses/{businessId}/employees/{employeeId}/permissions` [İşleyici](../Rezervise.Application/Features/Employees/Commands/SetEmployeePermissions/SetEmployeePermissionsCommandHandler.cs) | JWT | — | `EmployeePermissionsRequest` | `Guid` | — |

### BusinessSpecialClosure

[Controller](../Rezervise.Api.Mobil/Controllers/BusinessSpecialClosureController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/business-special-closures/business/{businessId}` [İşleyici](../Rezervise.Application/Features/BusinessSpecialClosures/Queries/GetBusinessSpecialClosures/GetBusinessSpecialClosuresQueryHandler.cs) | JWT | `fromDate DateTime?`, `toDate DateTime?` | — | `List<BusinessSpecialClosureDto>` | — |
| `POST /api/business-special-closures` [İşleyici](../Rezervise.Application/Features/BusinessSpecialClosures/Commands/CreateBusinessSpecialClosure/CreateBusinessSpecialClosureCommandHandler.cs) | JWT | — | `CreateBusinessSpecialClosureCommand` | `Guid` | — |
| `PUT /api/business-special-closures/{id}` [İşleyici](../Rezervise.Application/Features/BusinessSpecialClosures/Commands/UpdateBusinessSpecialClosure/UpdateBusinessSpecialClosureCommandHandler.cs) | JWT | — | `UpdateBusinessSpecialClosureCommand` | `Guid` | id |
| `DELETE /api/business-special-closures/{id}` [İşleyici](../Rezervise.Application/Features/BusinessSpecialClosures/Commands/DeleteBusinessSpecialClosure/DeleteBusinessSpecialClosureCommandHandler.cs) | JWT | — | — | `Guid` | — |

### BusinessSpecialWorkingHours

[Controller](../Rezervise.Api.Mobil/Controllers/BusinessSpecialWorkingHoursController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/businesses/{businessId}/special-working-hours` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetBusinessSpecialWorkingHours/GetBusinessSpecialWorkingHoursQueryHandler.cs) | JWT | `startDate DateTime? = null`, `endDate DateTime? = null` | — | `List<BusinessSpecialWorkingHourDto>` | — |
| `POST /api/businesses/{businessId}/employees/{employeeId}/special-working-hours/{specialWorkingHourId}/approve` [İşleyici](../Rezervise.Application/Features/Employees/Commands/ApproveEmployeeSpecialWorkingHour/ApproveEmployeeSpecialWorkingHourCommandHandler.cs) | JWT | — | — | `Guid` | — |
| `POST /api/businesses/{businessId}/employees/{employeeId}/special-working-hours/{specialWorkingHourId}/reject` [İşleyici](../Rezervise.Application/Features/Employees/Commands/RejectEmployeeSpecialWorkingHour/RejectEmployeeSpecialWorkingHourCommandHandler.cs) | JWT | — | `SpecialWorkingHourDecisionRequest?` | `Guid` | — |

### Campaign

[Controller](../Rezervise.Api.Mobil/Controllers/CampaignController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Campaign/create` [İşleyici](../Rezervise.Application/Features/Marketing/Commands/CreateCampaign/CreateCampaignCommandHandler.cs) | JWT | — | `CreateCampaignCommand` | `Guid` | — |
| `POST /api/Campaign/spend` [İşleyici](../Rezervise.Application/Features/Marketing/Commands/RecordCampaignSpend/RecordCampaignSpendCommandHandler.cs) | JWT | — | `RecordCampaignSpendCommand` | `Guid` | — |
| `POST /api/Campaign/attribute` [İşleyici](../Rezervise.Application/Features/Marketing/Commands/AttributeAppointment/AttributeAppointmentCommandHandler.cs) | JWT | — | `AttributeAppointmentCommand` | `Guid` | — |
| `GET /api/Campaign/roi/{campaignId}` [İşleyici](../Rezervise.Application/Features/Marketing/Queries/GetCampaignRoi/GetCampaignRoiQueryHandler.cs) | JWT | `fromDate DateTime?`, `toDate DateTime?` | — | `CampaignRoiDto` | — |

### Cash

[Controller](../Rezervise.Api.Mobil/Controllers/CashController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Cash/register` [İşleyici](../Rezervise.Application/Features/Cash/Commands/CreateCashRegister/CreateCashRegisterCommandHandler.cs) | JWT | — | `CreateCashRegisterCommand` | `Guid` | — |
| `POST /api/Cash/open` [İşleyici](../Rezervise.Application/Features/Cash/Commands/OpenCashSession/OpenCashSessionCommandHandler.cs) | JWT | — | `OpenCashSessionCommand` | `Guid` | — |
| `POST /api/Cash/close` [İşleyici](../Rezervise.Application/Features/Cash/Commands/CloseCashSession/CloseCashSessionCommandHandler.cs) | JWT | — | `CloseCashSessionCommand` | `CashSessionCloseResult` | — |
| `POST /api/Cash/movement` [İşleyici](../Rezervise.Application/Features/Cash/Commands/AddCashMovement/AddCashMovementCommandHandler.cs) | JWT | — | `AddCashMovementCommand` | `Guid` | — |
| `POST /api/Cash/register/{id}/deactivate` [İşleyici](../Rezervise.Application/Features/Cash/Commands/SetCashRegisterActive/SetCashRegisterActiveCommandHandler.cs) | JWT | — | — | `Guid` | — |
| `POST /api/Cash/register/{id}/activate` [İşleyici](../Rezervise.Application/Features/Cash/Commands/SetCashRegisterActive/SetCashRegisterActiveCommandHandler.cs) | JWT | — | — | `Guid` | — |

### Commission

[Controller](../Rezervise.Api.Mobil/Controllers/CommissionController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Commission/rule` [İşleyici](../Rezervise.Application/Features/Commissions/Commands/CreateCommissionRule/CreateCommissionRuleCommandHandler.cs) | JWT | — | `CreateCommissionRuleCommand` | `Guid` | ownerId |
| `POST /api/Commission/accrue` [İşleyici](../Rezervise.Application/Features/Commissions/Commands/AccrueCommission/AccrueCommissionCommandHandler.cs) | JWT | — | `AccrueCommissionCommand` | `Guid` | ownerId |
| `POST /api/Commission/reverse` [İşleyici](../Rezervise.Application/Features/Commissions/Commands/ReverseCommissionAccrual/ReverseCommissionAccrualCommandHandler.cs) | JWT | — | `ReverseCommissionAccrualCommand` | `Guid` | ownerId |

### Consent

[Controller](../Rezervise.Api.Mobil/Controllers/ConsentController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Consent/set` [İşleyici](../Rezervise.Application/Features/Consents/Commands/SetCommunicationConsent/SetCommunicationConsentCommandHandler.cs) | JWT | — | `SetCommunicationConsentCommand` | `Guid` | — |
| `GET /api/Consent/can-contact` [İşleyici](../Rezervise.Application/Features/Consents/Queries/CanContact/CanContactQueryHandler.cs) | JWT | `businessId Guid`, `customerId Guid`, `channel EnumConsentChannel`, `purpose EnumConsentPurpose` | — | `bool` | — |

### EmployeeLeaves

[Controller](../Rezervise.Api.Mobil/Controllers/EmployeeLeavesController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/employees/{employeeId}/leaves` [İşleyici](../Rezervise.Application/Features/Employees/Commands/CreateTimeOff/CreateTimeOffCommandHandler.cs) | JWT | — | `EmployeeLeaveRequest` | `Guid` | — |
| `GET /api/employees/{employeeId}/leaves` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetTimeOffs/GetTimeOffsQueryHandler.cs) | JWT | `startDate DateTime? = null`, `endDate DateTime? = null`, `status EnumTimeOffStatus? = null` | — | `List<EmployeeTimeOffDto>` | — |
| `GET /api/employees/{employeeId}/leaves/{leaveId}` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetTimeOffById/GetTimeOffByIdQueryHandler.cs) | JWT | — | — | `EmployeeTimeOffDto` | — |
| `PUT /api/employees/{employeeId}/leaves/{leaveId}` [İşleyici](../Rezervise.Application/Features/Employees/Commands/UpdateTimeOff/UpdateTimeOffCommandHandler.cs) | JWT | — | `EmployeeLeaveRequest` | `Guid` | — |
| `DELETE /api/employees/{employeeId}/leaves/{leaveId}` [İşleyici](../Rezervise.Application/Features/Employees/Commands/DeleteTimeOff/DeleteTimeOffCommandHandler.cs) | JWT | — | — | `Guid` | — |
| `POST /api/employees/{employeeId}/leaves/{leaveId}/approve` [İşleyici](../Rezervise.Application/Features/Employees/Commands/ApproveTimeOff/ApproveTimeOffCommandHandler.cs) | JWT | — | — | `Guid` | — |
| `POST /api/employees/{employeeId}/leaves/{leaveId}/reject` [İşleyici](../Rezervise.Application/Features/Employees/Commands/RejectTimeOff/RejectTimeOffCommandHandler.cs) | JWT | — | — | `Guid` | — |
| `POST /api/employees/{employeeId}/leaves/{leaveId}/cancel` [İşleyici](../Rezervise.Application/Features/Employees/Commands/CancelTimeOff/CancelTimeOffCommandHandler.cs) | JWT | — | — | `Guid` | — |

### Employees

[Controller](../Rezervise.Api.Mobil/Controllers/EmployeesController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/employees/{id}` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetEmployeeById/GetEmployeeByIdQueryHandler.cs) | JWT | — | — | `EmployeeDto` | — |
| `POST /api/employees/{id}/activate` [İşleyici](../Rezervise.Application/Features/Employees/Commands/ActivateEmployee/ActivateEmployeeCommandHandler.cs) | JWT | — | `ActivateEmployeeCommand` | `Guid` | employeeId, ownerId |
| `POST /api/employees/{id}/deactivate` [İşleyici](../Rezervise.Application/Features/Employees/Commands/DeactivateEmployee/DeactivateEmployeeCommandHandler.cs) | JWT | — | `DeactivateEmployeeCommand` | `EmployeeDeactivationResultDto` | employeeId, ownerId |
| `GET /api/employees/{id}/permissions` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetEmployeePermissions/GetEmployeePermissionsQueryHandler.cs) | JWT | — | — | `EmployeePermissionsDto` | — |
| `GET /api/employees/{id}/working-hours` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetEmployeeWorkingHours/GetEmployeeWorkingHoursQueryHandler.cs) | JWT | — | — | `List<EmployeeWorkingHourDto>` | — |
| `GET /api/employees/{employeeId}/services` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetEmployeeServices/GetEmployeeServicesQueryHandler.cs) | JWT | — | — | `List<ServiceDto>` | — |
| `GET /api/Employee/{employeeId}/services` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetEmployeeServices/GetEmployeeServicesQueryHandler.cs) | JWT | — | — | `List<ServiceDto>` | — |
| `PUT /api/employees/{employeeId}/services` [İşleyici](../Rezervise.Application/Features/Employees/Commands/UpdateEmployeeServices/UpdateEmployeeServicesCommandHandler.cs) | JWT | — | `UpdateEmployeeServicesRequest` | `List<Guid>` | — |
| `PUT /api/Employee/{employeeId}/services` [İşleyici](../Rezervise.Application/Features/Employees/Commands/UpdateEmployeeServices/UpdateEmployeeServicesCommandHandler.cs) | JWT | — | `UpdateEmployeeServicesRequest` | `List<Guid>` | — |
| `PUT /api/employees/{id}/working-hours` [İşleyici](../Rezervise.Application/Features/Employees/Commands/UpdateEmployeeWorkingHours/UpdateEmployeeWorkingHoursCommandHandler.cs) | JWT | — | `List<EmployeeWorkingHourInput>` | `Guid` | — |
| `POST /api/employees/{id}/account` [İşleyici](../Rezervise.Application/Features/Employees/Commands/LinkEmployeeAccount/LinkEmployeeAccountCommandHandler.cs) | JWT | — | `LinkEmployeeAccountRequest` | `Guid` | — |
| `GET /api/employees/{id}/account` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetEmployeeAccount/GetEmployeeAccountQueryHandler.cs) | JWT | — | — | `EmployeeAccountDto` | — |
| `PUT /api/employees/{id}/account` [İşleyici](../Rezervise.Application/Features/Employees/Commands/UpdateEmployeeAccount/UpdateEmployeeAccountCommandHandler.cs) | JWT | — | `UpdateEmployeeAccountRequest?` | `Guid` | — |
| `DELETE /api/employees/{id}/account` [İşleyici](../Rezervise.Application/Features/Employees/Commands/RemoveEmployeeAccount/RemoveEmployeeAccountCommandHandler.cs) | JWT | — | — | `Guid` | — |

### EmployeeSpecialWorkingHours

[Controller](../Rezervise.Api.Mobil/Controllers/EmployeeSpecialWorkingHoursController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/employees/{employeeId}/special-working-hours` [İşleyici](../Rezervise.Application/Features/Employees/Queries/GetEmployeeSpecialWorkingHours/GetEmployeeSpecialWorkingHoursQueryHandler.cs) | JWT | `startDate DateTime? = null`, `endDate DateTime? = null` | — | `List<EmployeeSpecialWorkingHourDto>` | — |
| `POST /api/employees/{employeeId}/special-working-hours` [İşleyici](../Rezervise.Application/Features/Employees/Commands/CreateEmployeeSpecialWorkingHour/CreateEmployeeSpecialWorkingHourCommandHandler.cs) | JWT | — | `EmployeeSpecialWorkingHourInput` | `Guid` | — |
| `PUT /api/employees/{employeeId}/special-working-hours/{specialWorkingHourId}` [İşleyici](../Rezervise.Application/Features/Employees/Commands/UpdateEmployeeSpecialWorkingHour/UpdateEmployeeSpecialWorkingHourCommandHandler.cs) | JWT | — | `EmployeeSpecialWorkingHourInput` | `Guid` | — |
| `DELETE /api/employees/{employeeId}/special-working-hours/{specialWorkingHourId}` [İşleyici](../Rezervise.Application/Features/Employees/Commands/DeleteEmployeeSpecialWorkingHour/DeleteEmployeeSpecialWorkingHourCommandHandler.cs) | JWT | — | — | `Guid` | — |

### Favorite

[Controller](../Rezervise.Api.Mobil/Controllers/FavoriteController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/Favorite/user/{userId}` [İşleyici](../Rezervise.Application/Features/Favorites/Queries/GetFavoritesByUser/GetFavoritesByUserQueryHandler.cs) | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<FavoriteDto>` | — |
| `GET /api/Favorite/check` [İşleyici](../Rezervise.Application/Features/Favorites/Queries/CheckFavorite/CheckFavoriteQueryHandler.cs) | JWT | `userId Guid`, `businessId Guid` | — | `bool` | — |
| `POST /api/Favorite` [İşleyici](../Rezervise.Application/Features/Favorites/Commands/AddFavorite/AddFavoriteCommandHandler.cs) | JWT | — | `AddFavoriteCommand` | `Guid` | userId |
| `DELETE /api/Favorite` [İşleyici](../Rezervise.Application/Features/Favorites/Commands/RemoveFavorite/RemoveFavoriteCommandHandler.cs) | JWT | — | `RemoveFavoriteCommand` | `Guid` | userId |

### Import

[Controller](../Rezervise.Api.Mobil/Controllers/ImportController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Import/create` [İşleyici](../Rezervise.Application/Features/Imports/Commands/CreateImportJob/CreateImportJobCommandHandler.cs) | JWT | — | `CreateImportJobCommand` | `Guid` | — |
| `POST /api/Import/execute` [İşleyici](../Rezervise.Application/Features/Imports/Commands/ExecuteImportJob/ExecuteImportJobCommandHandler.cs) | JWT | — | `ExecuteImportJobCommand` | `Guid` | — |
| `GET /api/Import/result/{importJobId}` [İşleyici](../Rezervise.Application/Features/Imports/Queries/GetImportJobResult/GetImportJobResultQueryHandler.cs) | JWT | — | — | `ImportJobResultDto` | — |

### Notification

[Controller](../Rezervise.Api.Mobil/Controllers/NotificationController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/Notification/user/{userId}` [İşleyici](../Rezervise.Application/Features/Notifications/Queries/GetNotificationsByUser/GetNotificationsByUserQueryHandler.cs) | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<NotificationDto>` | — |
| `GET /api/Notification/user/{userId}/unread` [İşleyici](../Rezervise.Application/Features/Notifications/Queries/GetUnreadNotifications/GetUnreadNotificationsQueryHandler.cs) | JWT | — | — | `List<NotificationDto>` | — |
| `GET /api/Notification/{id}` [İşleyici](../Rezervise.Application/Features/Notifications/Queries/GetNotificationById/GetNotificationByIdQueryHandler.cs) | JWT | — | — | `NotificationDto` | — |
| `POST /api/Notification/{id}/mark-as-read` [İşleyici](../Rezervise.Application/Features/Notifications/Commands/MarkAsRead/MarkAsReadCommandHandler.cs) | JWT | — | `MarkAsReadCommand` | `Guid` | notificationId |
| `POST /api/Notification/user/{userId}/mark-all-as-read` [İşleyici](../Rezervise.Application/Features/Notifications/Commands/MarkAllAsRead/MarkAllAsReadCommandHandler.cs) | JWT | — | `MarkAllAsReadCommand` | `int` | — |
| `DELETE /api/Notification/{id}` [İşleyici](../Rezervise.Application/Features/Notifications/Commands/DeleteNotification/DeleteNotificationCommandHandler.cs) | JWT | — | `DeleteNotificationCommand` | `Guid` | notificationId |
| `POST /api/Notification/user/{userId}/device-token` [İşleyici](../Rezervise.Application/Features/DeviceTokens/Commands/RegisterDeviceToken/RegisterDeviceTokenCommandHandler.cs) | JWT | — | `RegisterDeviceTokenCommand` | `Guid` | userId |
| `DELETE /api/Notification/user/{userId}/device-token` [İşleyici](../Rezervise.Application/Features/DeviceTokens/Commands/UnregisterDeviceToken/UnregisterDeviceTokenCommandHandler.cs) | JWT | — | `UnregisterDeviceTokenCommand` | `bool` | userId |

### Package

[Controller](../Rezervise.Api.Mobil/Controllers/PackageController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Package/create` [İşleyici](../Rezervise.Application/Features/Packages/Commands/CreateServicePackage/CreateServicePackageCommandHandler.cs) | JWT | — | `CreateServicePackageCommand` | `Guid` | — |
| `POST /api/Package/purchase` [İşleyici](../Rezervise.Application/Features/Packages/Commands/PurchasePackage/PurchasePackageCommandHandler.cs) | JWT | — | `PurchasePackageCommand` | `Guid` | — |
| `POST /api/Package/reserve` [İşleyici](../Rezervise.Application/Features/Packages/Commands/ReservePackageSession/ReservePackageSessionCommandHandler.cs) | JWT | — | `ReservePackageSessionCommand` | `Guid` | — |
| `POST /api/Package/consume` [İşleyici](../Rezervise.Application/Features/Packages/Commands/ConsumePackageSession/ConsumePackageSessionCommandHandler.cs) | JWT | — | `ConsumePackageSessionCommand` | `Guid` | — |
| `POST /api/Package/release` [İşleyici](../Rezervise.Application/Features/Packages/Commands/ReleasePackageSession/ReleasePackageSessionCommandHandler.cs) | JWT | — | `ReleasePackageSessionCommand` | `Guid` | — |
| `GET /api/Package/{customerPackageId}/balance` [İşleyici](../Rezervise.Application/Features/Packages/Queries/GetCustomerPackageBalance/GetCustomerPackageBalanceQueryHandler.cs) | JWT | — | — | `CustomerPackageBalanceDto` | — |

### Product

[Controller](../Rezervise.Api.Mobil/Controllers/ProductController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Product` [İşleyici](../Rezervise.Application/Features/Inventory/Commands/CreateProduct/CreateProductCommandHandler.cs) | JWT | — | `CreateProductCommand` | `Guid` | ownerId |
| `POST /api/Product/stock-movement` [İşleyici](../Rezervise.Application/Features/Inventory/Commands/RecordStockMovement/RecordStockMovementCommandHandler.cs) | JWT | — | `RecordStockMovementCommand` | `Guid` | ownerId |
| `POST /api/Product/service-material` [İşleyici](../Rezervise.Application/Features/Inventory/Commands/DefineServiceMaterial/DefineServiceMaterialCommandHandler.cs) | JWT | — | `DefineServiceMaterialCommand` | `Guid` | ownerId |
| `POST /api/Product/consume` [İşleyici](../Rezervise.Application/Features/Inventory/Commands/ConsumeServiceMaterials/ConsumeServiceMaterialsCommandHandler.cs) | JWT | — | `ConsumeServiceMaterialsCommand` | `int` | ownerId |
| `GET /api/Product/low-stock/{businessId}` [İşleyici](../Rezervise.Application/Features/Inventory/Queries/GetLowStockProducts/GetLowStockProductsQueryHandler.cs) | JWT | — | — | `List<LowStockProductDto>` | — |

### PublicPage

[Controller](../Rezervise.Api.Mobil/Controllers/PublicPageController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/PublicPage/publish` [İşleyici](../Rezervise.Application/Features/PublicPages/Commands/PublishPublicPage/PublishPublicPageCommandHandler.cs) | JWT | — | `PublishPublicPageCommand` | `Guid` | — |
| `GET /api/PublicPage/by-slug/{slug}` [İşleyici](../Rezervise.Application/Features/PublicPages/Queries/GetPublicPageBySlug/GetPublicPageBySlugQueryHandler.cs) | Açık | — | — | `PublicPageDto` | — |
| `POST /api/PublicPage/tracking/event` [İşleyici](../Rezervise.Application/Features/Tracking/Commands/RecordTrackingEvent/RecordTrackingEventCommandHandler.cs) | Açık | — | `RecordTrackingEventCommand` | `bool` | — |
| `GET /api/PublicPage/stats/{businessId}` [İşleyici](../Rezervise.Application/Features/Tracking/Queries/GetTrackingLinkStats/GetTrackingLinkStatsQueryHandler.cs) | JWT | — | — | `List<TrackingLinkStatsDto>` | — |

### Reengagement

[Controller](../Rezervise.Api.Mobil/Controllers/ReengagementController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Reengagement/rule` [İşleyici](../Rezervise.Application/Features/Reengagement/Commands/CreateReengagementRule/CreateReengagementRuleCommandHandler.cs) | JWT | — | `CreateReengagementRuleCommand` | `Guid` | — |
| `GET /api/Reengagement/candidates/{businessId}` [İşleyici](../Rezervise.Application/Features/Reengagement/Queries/GetReengagementCandidates/GetReengagementCandidatesQueryHandler.cs) | JWT | — | — | `List<ReengagementCandidateDto>` | — |
| `POST /api/Reengagement/mark-notified` [İşleyici](../Rezervise.Application/Features/Reengagement/Commands/MarkReengagementNotified/MarkReengagementNotifiedCommandHandler.cs) | JWT | — | `MarkReengagementNotifiedCommand` | `Guid` | — |

### Report

[Controller](../Rezervise.Api.Mobil/Controllers/ReportController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/Report/dashboard` [İşleyici](../Rezervise.Application/Features/Reporting/Queries/GetBusinessDashboard/GetBusinessDashboardQueryHandler.cs) | JWT | `businessId Guid`, `date DateTime? = null` | — | `BusinessDashboardDto` | — |

### Review

[Controller](../Rezervise.Api.Mobil/Controllers/ReviewController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/Review/business/{businessId}` [İşleyici](../Rezervise.Application/Features/Reviews/Queries/GetByBusiness/GetReviewsByBusinessQueryHandler.cs) | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<ReviewDto>` | — |
| `GET /api/Review/user/{userId}` [İşleyici](../Rezervise.Application/Features/Reviews/Queries/GetByUser/GetReviewsByUserQueryHandler.cs) | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<ReviewDto>` | — |
| `GET /api/Review/{id}` [İşleyici](../Rezervise.Application/Features/Reviews/Queries/GetById/GetReviewByIdQueryHandler.cs) | JWT | — | — | `ReviewDto` | — |
| `POST /api/Review` [İşleyici](../Rezervise.Application/Features/Reviews/Commands/AddReview/AddReviewCommandHandler.cs) | JWT | — | `AddReviewCommand` | `Guid` | userId |
| `PUT /api/Review` [İşleyici](../Rezervise.Application/Features/Reviews/Commands/UpdateReview/UpdateReviewCommandHandler.cs) | JWT | — | `UpdateReviewCommand` | `Guid` | userId |
| `DELETE /api/Review/{id}` [İşleyici](../Rezervise.Application/Features/Reviews/Commands/DeleteReview/DeleteReviewCommandHandler.cs) | JWT | — | `DeleteReviewCommand` | `Guid` | reviewId, userId |
| `POST /api/Review/{id}/hide` [İşleyici](../Rezervise.Application/Features/Reviews/Commands/HideReview/HideReviewCommandHandler.cs) | Admin, SuperAdmin | — | `HideReviewCommand` | `Guid` | reviewId |
| `POST /api/Review/{id}/show` [İşleyici](../Rezervise.Application/Features/Reviews/Commands/ShowReview/ShowReviewCommandHandler.cs) | Admin, SuperAdmin | — | `ShowReviewCommand` | `Guid` | reviewId |

### Sale

[Controller](../Rezervise.Api.Mobil/Controllers/SaleController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Sale/create` [İşleyici](../Rezervise.Application/Features/Sales/Commands/CreateSale/CreateSaleCommandHandler.cs) | JWT | — | `CreateSaleCommand` | `Guid` | — |
| `POST /api/Sale/refund` [İşleyici](../Rezervise.Application/Features/Sales/Commands/RefundPayment/RefundPaymentCommandHandler.cs) | JWT | — | `RefundPaymentCommand` | `Guid` | — |
| `GET /api/Sale/daily-summary` [İşleyici](../Rezervise.Application/Features/Sales/Queries/GetDailySalesSummary/GetDailySalesSummaryQueryHandler.cs) | JWT | `businessId Guid`, `date DateTime` | — | `DailySalesSummaryDto` | — |

### ServiceCategory

[Controller](../Rezervise.Api.Mobil/Controllers/ServiceCategoryController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/ServiceCategory/tree` [İşleyici](../Rezervise.Application/Features/ServiceCategories/Queries/GetTree/GetServiceCategoryTreeQueryHandler.cs) | Açık | `lang string = "tr"`, `onlyActive bool = true` | — | `List<ServiceCategoryDto>` | — |
| `GET /api/ServiceCategory/flat` [İşleyici](../Rezervise.Application/Features/ServiceCategories/Queries/GetFlat/GetServiceCategoriesFlatQueryHandler.cs) | Açık | `lang string = "tr"`, `onlyActive bool = true`, `onlyLeaves bool = false`, `parentCategoryId Guid? = null` | — | `List<ServiceCategoryDto>` | — |
| `GET /api/ServiceCategory/{id}` [İşleyici](../Rezervise.Application/Features/ServiceCategories/Queries/GetById/GetServiceCategoryByIdQueryHandler.cs) | Açık | `lang string = "tr"` | — | `ServiceCategoryDto` | — |
| `GET /api/ServiceCategory/{id}/subcategories` [İşleyici](../Rezervise.Application/Features/ServiceCategories/Queries/GetSubCategories/GetServiceCategorySubCategoriesQueryHandler.cs) | Açık | `lang string = "tr"`, `onlyActive bool = true` | — | `List<ServiceCategoryDto>` | — |

### Service

[Controller](../Rezervise.Api.Mobil/Controllers/ServiceController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Service` [İşleyici](../Rezervise.Application/Features/Services/Commands/CreateService/CreateServiceCommandHandler.cs) | JWT | — | `CreateServiceCommand` | `Guid` | ownerId |
| `PUT /api/Service` [İşleyici](../Rezervise.Application/Features/Services/Commands/UpdateService/UpdateServiceCommandHandler.cs) | JWT | — | `UpdateServiceCommand` | `Guid` | ownerId |
| `POST /api/Service/{id}/activate` [İşleyici](../Rezervise.Application/Features/Services/Commands/ActivateService/ActivateServiceCommandHandler.cs) | JWT | — | `ActivateServiceCommand` | `Guid` | activatedBy, ownerId, serviceId |
| `POST /api/Service/{id}/deactivate` [İşleyici](../Rezervise.Application/Features/Services/Commands/DeactivateService/DeactivateServiceCommandHandler.cs) | JWT | — | `DeactivateServiceCommand` | `Guid` | deactivatedBy, ownerId, serviceId |
| `GET /api/Service/{id}` [İşleyici](../Rezervise.Application/Features/Services/Queries/GetServiceById/GetServiceByIdQueryHandler.cs) | JWT | — | — | `ServiceDto` | — |
| `GET /api/Service/business/{businessId}` [İşleyici](../Rezervise.Application/Features/Services/Queries/GetServicesByBusiness/GetServicesByBusinessQueryHandler.cs) | JWT | `isActive bool? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<ServiceDto>` | — |
| `GET /api/Service/{serviceId}/employees` [İşleyici](../Rezervise.Application/Features/Services/Queries/GetServiceEmployees/GetServiceEmployeesQueryHandler.cs) | JWT | — | — | `List<EmployeeDto>` | — |
| `POST /api/Service/{serviceId}/employees` [İşleyici](../Rezervise.Application/Features/Services/Commands/AssignEmployeesToService/AssignEmployeesToServiceCommandHandler.cs) | JWT | — | `AssignServiceEmployeesRequest` | `List<Guid>` | — |
| `DELETE /api/Service/{serviceId}/employees/{employeeId}` [İşleyici](../Rezervise.Application/Features/Services/Commands/RemoveEmployeeFromService/RemoveEmployeeFromServiceCommandHandler.cs) | JWT | — | — | `Guid` | — |
| `GET /api/Service/search` [İşleyici](../Rezervise.Application/Features/Services/Queries/SearchServices/SearchServicesQueryHandler.cs) | Açık | `businessId Guid? = null`, `serviceCategoryId Guid? = null`, `isActive bool? = null`, `searchTerm string? = null`, `pageNumber int = 1`, `pageSize int = 20` | — | `List<ServiceDto>` | — |

### Subscription

[Controller](../Rezervise.Api.Mobil/Controllers/SubscriptionController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/Subscription/plans` [İşleyici](../Rezervise.Application/Features/Subscriptions/Queries/GetAvailableSubscriptionPlans/GetAvailableSubscriptionPlansQueryHandler.cs) | JWT | `billingPeriod EnumBillingPeriod?` | — | `IReadOnlyList<SubscriptionPlanOfferDto>` | — |
| `GET /api/Subscription/me` [İşleyici](../Rezervise.Application/Features/Subscriptions/Queries/GetMySubscription/GetMySubscriptionQueryHandler.cs) | JWT | `businessId Guid` | — | `SubscriptionSummaryDto?` | — |
| `POST /api/Subscription/purchase` [İşleyici](../Rezervise.Application/Features/Subscriptions/Commands/PurchaseSubscription/PurchaseSubscriptionCommandHandler.cs) | JWT | — | `PurchaseSubscriptionCommand` | `PurchaseSubscriptionResultDto` | — |
| `GET /api/Subscription/me/payments` [İşleyici](../Rezervise.Application/Features/Subscriptions/Queries/GetMySubscriptionPayments/GetMySubscriptionPaymentsQueryHandler.cs) | JWT | `businessId Guid`, `fromDate DateTime?`, `toDate DateTime?`, `page int?`, `pageSize int?` | — | `AdminPagedResult<SubscriptionPaymentDto>` | — |
| `POST /api/Subscription/me/cancel` [İşleyici](../Rezervise.Application/Features/Subscriptions/Commands/CancelMySubscription/CancelMySubscriptionCommandHandler.cs) | JWT | — | `CancelMySubscriptionCommand` | `SubscriptionSummaryDto` | — |
| `POST /api/Subscription/me/refund` [İşleyici](../Rezervise.Application/Features/Subscriptions/Commands/RequestSubscriptionRefund/RequestSubscriptionRefundCommandHandler.cs) | JWT | — | `RequestSubscriptionRefundCommand` | `SubscriptionRefundResultDto` | — |
| `POST /api/Subscription/me/change-plan` [İşleyici](../Rezervise.Application/Features/Subscriptions/Commands/ChangeSubscriptionPlan/ChangeSubscriptionPlanCommand.cs) | JWT | — | `ChangeSubscriptionPlanCommand` | `PlanChangeResultDto` | — |
| `POST /api/Subscription/plan` [İşleyici](../Rezervise.Application/Features/Subscriptions/Commands/CreatePlan/CreatePlanCommandHandler.cs) | Admin,SuperAdmin | — | `CreatePlanCommand` | `Guid` | — |
| `POST /api/Subscription/assign` [İşleyici](../Rezervise.Application/Features/Subscriptions/Commands/AssignSubscription/AssignSubscriptionCommandHandler.cs) | Admin,SuperAdmin | — | `AssignSubscriptionCommand` | `Guid` | — |
| `POST /api/Subscription/override` [İşleyici](../Rezervise.Application/Features/Subscriptions/Commands/GrantFeatureOverride/GrantFeatureOverrideCommandHandler.cs) | Admin,SuperAdmin | — | `GrantFeatureOverrideCommand` | `Guid` | — |

### User

[Controller](../Rezervise.Api.Mobil/Controllers/UserController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/User/change-password` [İşleyici](../Rezervise.Application/Features/Users/Commands/ChangePassword/ChangePasswordCommandHandler.cs) | JWT | — | `ChangePasswordCommand` | `Guid` | userId |
| `PUT /api/User/profile` [İşleyici](../Rezervise.Application/Features/Users/Commands/UpdateUserProfile/UpdateUserProfileCommandHandler.cs) | JWT | — | `UpdateUserProfileCommand` | `Guid` | userId |
| `PUT /api/User/language` [İşleyici](../Rezervise.Application/Features/Users/Commands/UpdateUserLanguage/UpdateUserLanguageCommandHandler.cs) | JWT | — | `UpdateUserLanguageCommand` | `Guid` | userId |
| `GET /api/User/{id}` [İşleyici](../Rezervise.Application/Features/Users/Queries/GetUserById/GetUserByIdQueryHandler.cs) | JWT | — | — | `UserDto` | — |
| `GET /api/User/email/{email}` [İşleyici](../Rezervise.Application/Features/Users/Queries/GetUserByEmail/GetUserByEmailQueryHandler.cs) | Admin, SuperAdmin | — | — | `UserDto` | — |
| `POST /api/User/verify-email` [İşleyici](../Rezervise.Application/Features/Users/Commands/VerifyEmail/VerifyEmailCommandHandler.cs) | JWT | — | `VerifyEmailCommand` | `Guid` | userId |
| `POST /api/User/delete-account` [İşleyici](../Rezervise.Application/Features/Users/Commands/DeleteAccount/DeleteAccountCommandHandler.cs) | JWT | — | `DeleteAccountCommand` | `bool` | — |

### Waitlist

[Controller](../Rezervise.Api.Mobil/Controllers/WaitlistController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `POST /api/Waitlist/join` [İşleyici](../Rezervise.Application/Features/Waitlist/Commands/JoinWaitlist/JoinWaitlistCommandHandler.cs) | JWT | — | `JoinWaitlistCommand` | `Guid` | — |
| `POST /api/Waitlist/offers` [İşleyici](../Rezervise.Application/Features/Waitlist/Commands/CreateWaitlistOffers/CreateWaitlistOffersCommandHandler.cs) | JWT | — | `CreateWaitlistOffersCommand` | `List<Guid>` | — |
| `POST /api/Waitlist/accept` [İşleyici](../Rezervise.Application/Features/Waitlist/Commands/AcceptWaitlistOffer/AcceptWaitlistOfferCommandHandler.cs) | JWT | — | `AcceptWaitlistOfferCommand` | `Guid` | — |
| `POST /api/Waitlist/cancel` [İşleyici](../Rezervise.Application/Features/Waitlist/Commands/CancelWaitlistEntry/CancelWaitlistEntryCommandHandler.cs) | JWT | — | `CancelWaitlistEntryCommand` | `Guid` | — |

### WorkingHour

[Controller](../Rezervise.Api.Mobil/Controllers/WorkingHourController.cs)

| Yöntem ve yol | Erişim | Sorgu veya başlık | JSON gövdesi | Başarıda `value` | Sunucu atar |
|---|---|---|---|---|---|
| `GET /api/WorkingHour/business/{businessId}` [İşleyici](../Rezervise.Application/Features/WorkingHours/Queries/GetByBusiness/GetWorkingHoursByBusinessQueryHandler.cs) | JWT | — | — | `List<WorkingHourDto>` | — |
| `GET /api/WorkingHour/business/{businessId}/day/{day}` [İşleyici](../Rezervise.Application/Features/WorkingHours/Queries/GetByDay/GetWorkingHourByDayQueryHandler.cs) | JWT | — | — | `WorkingHourDto` | — |
| `POST /api/WorkingHour` [İşleyici](../Rezervise.Application/Features/WorkingHours/Commands/AddWorkingHour/AddWorkingHourCommandHandler.cs) | JWT | — | `AddWorkingHourCommand` | `Guid` | ownerId |
| `PUT /api/WorkingHour` [İşleyici](../Rezervise.Application/Features/WorkingHours/Commands/UpdateWorkingHour/UpdateWorkingHourCommandHandler.cs) | JWT | — | `UpdateWorkingHourCommand` | `Guid` | ownerId |
| `DELETE /api/WorkingHour/{id}` [İşleyici](../Rezervise.Application/Features/WorkingHours/Commands/RemoveWorkingHour/RemoveWorkingHourCommandHandler.cs) | JWT | — | `RemoveWorkingHourCommand` | `Guid` | ownerId, workingHourId |
| `POST /api/WorkingHour/{id}/close` [İşleyici](../Rezervise.Application/Features/WorkingHours/Commands/SetClosed/SetClosedCommandHandler.cs) | JWT | — | `SetClosedCommand` | `Guid` | ownerId, workingHourId |
| `POST /api/WorkingHour/{id}/open` [İşleyici](../Rezervise.Application/Features/WorkingHours/Commands/SetOpen/SetOpenCommandHandler.cs) | JWT | — | `SetOpenCommand` | `Guid` | ownerId, workingHourId |

<a id="alanlar"></a>
## Ek B. İstek ve yanıt alanları

Tip bağlantıları modelin kaynak tanımına gider. Alanlar JSON yazımıyla verilmiştir. `Guid` UUID metni, `TimeSpan` saat veya süre metni, `List<T>` ve `IReadOnlyList<T>` dizi, `Dictionary` anahtar–değer nesnesidir. `T?` null kabul eder. İş kuralı ek zorunluluk koyabilir. Varsayılanları ve JSON kurucularını modelden kontrol et. Otomatik eklenen Türkçe enum etiketleri, C# modelinde ayrıca tanımlanmadıysa burada görünmez. `DayOfWeek` Pazar=0 ile Cumartesi=6 arasındadır. `AdminPagedResult<T>` içindeki T ilgili satır tipidir.

| Tip | Alanlar veya enum değerleri |
|---|---|
| [AcceptWaitlistOfferCommand](../Rezervise.Application/Features/Waitlist/Commands/AcceptWaitlistOffer/AcceptWaitlistOfferCommand.cs) | `offerId Guid` |
| [AccrueCommissionCommand](../Rezervise.Application/Features/Commissions/Commands/AccrueCommission/AccrueCommissionCommand.cs) | `businessId Guid`, `ownerId Guid`, `employeeId Guid`, `saleLineId Guid?`, `serviceId Guid?`, `productId Guid?`, `baseAmount decimal` |
| [ActivateBusinessCommand](../Rezervise.Application/Features/Businesses/Commands/ActivateBusiness/ActivateBusinessCommand.cs) | `businessId Guid`, `ownerId Guid`, `activatedBy string?` |
| [ActivateEmployeeCommand](../Rezervise.Application/Features/Employees/Commands/ActivateEmployee/ActivateEmployeeCommand.cs) | `employeeId Guid`, `businessId Guid`, `ownerId Guid` |
| [ActivateServiceCommand](../Rezervise.Application/Features/Services/Commands/ActivateService/ActivateServiceCommand.cs) | `serviceId Guid`, `businessId Guid`, `ownerId Guid`, `activatedBy string?` |
| [AddCashMovementCommand](../Rezervise.Application/Features/Cash/Commands/AddCashMovement/AddCashMovementCommand.cs) | `cashSessionId Guid`, `movementType EnumCashMovementType`, `amount decimal`, `reason string?` |
| [AddFavoriteCommand](../Rezervise.Application/Features/Favorites/Commands/AddFavorite/AddFavoriteCommand.cs) | `userId Guid`, `businessId Guid`, `note string?` |
| [AddReviewCommand](../Rezervise.Application/Features/Reviews/Commands/AddReview/AddReviewCommand.cs) | `userId Guid`, `businessId Guid`, `appointmentId Guid?`, `rating int`, `comment string` |
| [AddToBlacklistCommand](../Rezervise.Application/Features/Blacklists/Commands/AddToBlacklist/AddToBlacklistCommand.cs) | `requesterId Guid`, `userId Guid`, `businessId Guid`, `reason string?` |
| [AddWorkingHourCommand](../Rezervise.Application/Features/WorkingHours/Commands/AddWorkingHour/AddWorkingHourCommand.cs) | `businessId Guid`, `ownerId Guid`, `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool` |
| [Address](../Rezervise.Domain/ValueObjects/Address.cs) | `cityId int`, `districtId int?`, `localityId int?`, `neighborhoodId int?`, `street string`, `buildingNumber string?`, `apartmentNumber string?`, `postalCode string?`, `coordinates Coordinates?` |
| [AddressDto](../Rezervise.Application/Common/DTOs/AddressDto.cs) | `cityId int`, `city string?`, `districtId int?`, `district string?`, `localityId int?`, `neighborhoodId int?`, `country string?`, `street string?`, `postalCode string?`, `buildingNumber string?`, `apartmentNumber string?`, `coordinates CoordinatesDto?`, `fullAddress string?` |
| [AdminPagedResult](../Rezervise.Application/Common/DTOs/AdminPagedResult.cs) | `items IReadOnlyList<T>`, `page int`, `pageSize int`, `totalCount long`, `totalPages int`, `hasMore bool` |
| [AppointmentDto](../Rezervise.Application/Common/DTOs/AppointmentDto.cs) | `id Guid`, `userId Guid`, `businessId Guid`, `serviceId Guid`, `employeeId Guid`, `appointmentDate DateTime`, `endTime DateTime?`, `status string`, `notes string?`, `cancellationReason string?`, `cancelledAt DateTime?`, `completedAt DateTime?`, `isReminderSent bool`, `reminderSentAt DateTime?`, `createdAt DateTime`, `userFullName string?`, `userEmail string?`, `businessName string?`, `serviceName string?`, `employeeFullName string?`, `employeeTitle string?` |
| [AppointmentHistoryDto](../Rezervise.Application/Common/DTOs/AppointmentHistoryDto.cs) | `id Guid`, `appointmentId Guid`, `oldStatus EnumAppointmentStatus`, `newStatus EnumAppointmentStatus`, `changeReason string?`, `changedAt DateTime`, `changedBy string?`, `ipAddress string?`, `userAgent string?`, `additionalData Dictionary<string, object>?`, `oldStatusName string`, `newStatusName string` |
| [AssignServiceEmployeesRequest](../Rezervise.Api.Mobil/Controllers/ServiceController.cs) | `employeeIds List<Guid>` |
| [AssignSubscriptionCommand](../Rezervise.Application/Features/Subscriptions/Commands/AssignSubscription/AssignSubscriptionCommand.cs) | `businessId Guid`, `planId Guid`, `startAt DateTime`, `endAt DateTime?` |
| [AttributeAppointmentCommand](../Rezervise.Application/Features/Marketing/Commands/AttributeAppointment/AttributeAppointmentCommand.cs) | `appointmentId Guid`, `businessId Guid`, `campaignId Guid?`, `trackingLinkId Guid?`, `firstTouchSource string?`, `lastTouchSource string?`, `attributionModel EnumAttributionModel` |
| [AutocompleteItemDto](../Rezervise.Application/Common/DTOs/AutocompleteItemDto.cs) | `id string`, `name string`, `type string`, `parentId string?`, `parentName string?` |
| [AvailableSlotDto](../Rezervise.Application/Common/DTOs/AvailableSlotDto.cs) | `startTime DateTime`, `endTime DateTime`, `isAvailable bool` |
| [BlacklistEntryDto](../Rezervise.Application/Common/DTOs/BlacklistEntryDto.cs) | `id Guid`, `userId Guid`, `userFullName string`, `userEmail string`, `userPhoneNumber string?`, `businessId Guid`, `businessName string`, `reason string?`, `appointmentCount int`, `blacklistedAt DateTime`, `removedAt DateTime?`, `removedBy string?`, `removeReason string?`, `isActive bool` |
| [BusinessCategoryDto](../Rezervise.Application/Common/DTOs/BusinessCategoryDto.cs) | `id Guid`, `name string`, `description string?`, `iconUrl string?`, `imageUrl string?`, `displayOrder int`, `isActive bool`, `correspondingBusinessType EnumBusinessType?`, `parentCategoryId Guid?`, `parentCategoryName string?`, `subCategoryCount int`, `businessCount int`, `subCategories List<BusinessCategoryDto>` |
| [BusinessDashboardDto](../Rezervise.Application/Features/Reporting/Queries/GetBusinessDashboard/BusinessDashboardDto.cs) | `businessId Guid`, `date DateTime`, `bugunkiRandevular int`, `tamamlanan int`, `iptaller int`, `noShow int`, `dolulukOrani decimal` |
| [BusinessDetailDto](../Rezervise.Application/Common/DTOs/BusinessDetailDto.cs) | `id Guid`, `name string`, `description string?`, `businessType EnumBusinessType`, `address AddressDto?`, `phoneNumber ContactValueDto?`, `email ContactValueDto?`, `websiteUrl string?`, `logoUrl string?`, `isActive bool`, `isVerified bool`, `isApproved bool`, `isClosureRequested bool`, `closureRequestedAt DateTime?`, `closureRequestReason string?`, `closedAt DateTime?`, `rating decimal?`, `totalReviews int`, `ownerId Guid`, `createdAt DateTime` |
| [BusinessDto](../Rezervise.Application/Common/DTOs/BusinessDto.cs) | `id Guid`, `name string`, `description string?`, `businessType EnumBusinessType`, `address string`, `phoneNumber string`, `email string`, `websiteUrl string?`, `logoUrl string?`, `isActive bool`, `isVerified bool`, `isApproved bool`, `isClosureRequested bool`, `closureRequestedAt DateTime?`, `closureRequestReason string?`, `closedAt DateTime?`, `rating decimal?`, `totalReviews int`, `ownerId Guid`, `createdAt DateTime` |
| [BusinessSpecialClosureDto](../Rezervise.Application/Common/DTOs/BusinessSpecialClosureDto.cs) | `id Guid`, `businessId Guid`, `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `startTime TimeSpan?`, `endTime TimeSpan?`, `reason string?` |
| [BusinessSpecialWorkingHourDto](../Rezervise.Application/Features/Employees/Queries/GetBusinessSpecialWorkingHours/GetBusinessSpecialWorkingHoursQuery.cs) | `id Guid`, `employeeId Guid`, `employeeName string`, `date DateTime`, `startTime TimeSpan`, `endTime TimeSpan`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?`, `isClosed bool`, `status EnumApprovalStatus`, `approvedBy string?` |
| [CampaignRoiDto](../Rezervise.Application/Common/DTOs/CampaignRoiDto.cs) | `campaignId Guid`, `campaignName string`, `totalSpend decimal`, `attributedAppointments int`, `attributedCompleted int`, `roasDesc string` |
| [CancelAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/CancelAppointment/CancelAppointmentCommand.cs) | `appointmentId Guid`, `userId Guid`, `reason string?`, `cancelledBy string?` |
| [CancelClosureRequestCommand](../Rezervise.Application/Features/Businesses/Commands/CancelClosureRequest/CancelClosureRequestCommand.cs) | `businessId Guid`, `ownerId Guid`, `cancelledBy string?` |
| [CancelMySubscriptionCommand](../Rezervise.Application/Features/Subscriptions/Commands/CancelMySubscription/CancelMySubscriptionCommandHandler.cs) | `businessId Guid` |
| [CancelWaitlistEntryCommand](../Rezervise.Application/Features/Waitlist/Commands/CancelWaitlistEntry/CancelWaitlistEntryCommand.cs) | `entryId Guid` |
| [CashSessionCloseResult](../Rezervise.Application/Features/Cash/Commands/CloseCashSession/CloseCashSessionCommand.cs) | `cashSessionId Guid`, `expectedCash decimal`, `countedCash decimal`, `difference decimal` |
| [ChangePasswordCommand](../Rezervise.Application/Features/Users/Commands/ChangePassword/ChangePasswordCommand.cs) | `userId Guid`, `currentPassword string`, `newPassword string` |
| [ChangeSubscriptionPlanCommand](../Rezervise.Application/Features/Subscriptions/Commands/ChangeSubscriptionPlan/ChangeSubscriptionPlanCommand.cs) | `businessId Guid`, `planId Guid`, `billingPeriod EnumBillingPeriod` |
| [CityDto](../Rezervise.Application/Common/DTOs/CityDto.cs) | `id int`, `name string`, `countryCode string`, `isActive bool` |
| [CloseCashSessionCommand](../Rezervise.Application/Features/Cash/Commands/CloseCashSession/CloseCashSessionCommand.cs) | `cashSessionId Guid`, `countedCash decimal` |
| [CompleteAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/CompleteAppointment/CompleteAppointmentCommand.cs) | `appointmentId Guid`, `businessId Guid`, `completedBy string?` |
| [ConfirmAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/ConfirmAppointment/ConfirmAppointmentCommand.cs) | `appointmentId Guid`, `businessId Guid`, `confirmedBy string?` |
| [ConsumeMaterialLine](../Rezervise.Application/Features/Inventory/Commands/ConsumeServiceMaterials/ConsumeServiceMaterialsCommand.cs) | `productId Guid`, `quantity decimal` |
| [ConsumePackageSessionCommand](../Rezervise.Application/Features/Packages/Commands/ConsumePackageSession/ConsumePackageSessionCommand.cs) | `customerPackageId Guid`, `serviceId Guid`, `appointmentId Guid` |
| [ConsumeServiceMaterialsCommand](../Rezervise.Application/Features/Inventory/Commands/ConsumeServiceMaterials/ConsumeServiceMaterialsCommand.cs) | `businessId Guid`, `ownerId Guid`, `appointmentId Guid`, `materials List<ConsumeMaterialLine>` |
| [ContactValueDto](../Rezervise.Application/Common/DTOs/ContactValueDto.cs) | `value string?` |
| [Coordinates](../Rezervise.Domain/ValueObjects/Coordinates.cs) | `latitude double?`, `longitude double?` |
| [CoordinatesDto](../Rezervise.Application/Common/DTOs/AddressDto.cs) | `latitude double?`, `longitude double?` |
| [CreateAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/CreateAppointment/CreateAppointmentCommand.cs) | `userId Guid`, `businessId Guid`, `serviceId Guid`, `employeeId Guid`, `appointmentDate DateTime`, `notes string?` |
| [CreateBusinessCommand](../Rezervise.Application/Features/Businesses/Commands/CreateBusiness/CreateBusinessCommand.cs) | `name string`, `description string?`, `businessType EnumBusinessType`, `address Address`, `phoneNumber PhoneNumber`, `email Email`, `websiteUrl string?`, `logoUrl string?`, `ownerId Guid`, `categoryId Guid?`, `planId Guid?`, `workingHours List<WorkingHourInput>?`, `ownerWorksWithBusinessHours bool?` |
| [CreateBusinessSpecialClosureCommand](../Rezervise.Application/Features/BusinessSpecialClosures/Commands/CreateBusinessSpecialClosure/CreateBusinessSpecialClosureCommand.cs) | `businessId Guid`, `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `startTime TimeSpan?`, `endTime TimeSpan?`, `reason string?` |
| [CreateCampaignCommand](../Rezervise.Application/Features/Marketing/Commands/CreateCampaign/CreateCampaignCommand.cs) | `businessId Guid`, `name string`, `channel EnumCampaignChannel`, `externalCampaignId string?`, `startAt DateTime?`, `endAt DateTime?` |
| [CreateCashRegisterCommand](../Rezervise.Application/Features/Cash/Commands/CreateCashRegister/CreateCashRegisterCommand.cs) | `businessId Guid`, `name string` |
| [CreateCategoryCommand](../Rezervise.Application/Features/BusinessCategories/Commands/CreateCategory/CreateCategoryCommand.cs) | `name string`, `description string?`, `iconUrl string?`, `imageUrl string?`, `displayOrder int`, `correspondingBusinessType EnumBusinessType?`, `parentCategoryId Guid?` |
| [CreateCommissionRuleCommand](../Rezervise.Application/Features/Commissions/Commands/CreateCommissionRule/CreateCommissionRuleCommand.cs) | `businessId Guid`, `ownerId Guid`, `employeeId Guid?`, `serviceId Guid?`, `productId Guid?`, `calculationType EnumCommissionCalculationType`, `rate decimal`, `fixedAmount decimal`, `effectiveFrom DateTime`, `effectiveTo DateTime?` |
| [CreateEmployeeCommand](../Rezervise.Application/Features/Employees/Commands/CreateEmployee/CreateEmployeeCommand.cs) | `firstName string`, `lastName string`, `title string?`, `bio string?`, `profilePictureUrl string?`, `phoneNumber string`, `email string?`, `businessId Guid`, `ownerId Guid`, `displayOrder int`, `createAccount bool`, `accountEmail string?`, `password string?`, `workingHours List<EmployeeWorkingHourInput>?` |
| [CreateImportJobCommand](../Rezervise.Application/Features/Imports/Commands/CreateImportJob/CreateImportJobCommand.cs) | `businessId Guid`, `sourceSystem string`, `fileName string`, `csvContent string` |
| [CreatePlanCommand](../Rezervise.Application/Features/Subscriptions/Commands/CreatePlan/CreatePlanCommand.cs) | `name string`, `maxEmployeeCount int`, `monthlyNetAmount decimal?`, `yearlyNetAmount decimal?`, `vatRate decimal`, `price decimal`, `currency string`, `billingPeriod Domain.Enums.EnumBillingPeriod`, `features List<CreatePlanFeatureDto>` |
| [CreatePlanFeatureDto](../Rezervise.Application/Features/Subscriptions/Commands/CreatePlan/CreatePlanCommand.cs) | `featureId Guid`, `isEnabled bool`, `includedQuota int?` |
| [CreateProductCommand](../Rezervise.Application/Features/Inventory/Commands/CreateProduct/CreateProductCommand.cs) | `businessId Guid`, `ownerId Guid`, `sku string`, `barcode string?`, `name string`, `categoryId Guid?`, `unit string`, `purchasePrice decimal`, `salePrice decimal`, `minimumStock decimal` |
| [CreateReengagementRuleCommand](../Rezervise.Application/Features/Reengagement/Commands/CreateReengagementRule/CreateReengagementRuleCommand.cs) | `businessId Guid`, `serviceId Guid?`, `templateMessage string`, `intervalDays int`, `leadDays int`, `maxMessagesPerCycle int`, `cooldownDays int`, `isEnabled bool` |
| [CreateSaleCommand](../Rezervise.Application/Features/Sales/Commands/CreateSale/CreateSaleCommand.cs) | `businessId Guid`, `appointmentId Guid?`, `customerId Guid?`, `currency string?`, `discountTotal decimal`, `lines List<SaleLineInput>`, `payments List<PaymentInput>` |
| [CreateServiceCommand](../Rezervise.Application/Features/Services/Commands/CreateService/CreateServiceCommand.cs) | `name string`, `description string?`, `price decimal?`, `currency string`, `durationInMinutes int`, `serviceCategoryId Guid`, `businessId Guid`, `ownerId Guid` |
| [CreateServicePackageCommand](../Rezervise.Application/Features/Packages/Commands/CreateServicePackage/CreateServicePackageCommand.cs) | `businessId Guid`, `name string`, `price decimal`, `validityDays int`, `items List<ServicePackageItemInput>` |
| [CreateWaitlistOffersCommand](../Rezervise.Application/Features/Waitlist/Commands/CreateWaitlistOffers/CreateWaitlistOffersCommand.cs) | `businessId Guid`, `slotStart DateTime`, `serviceId Guid`, `maxOffers int` |
| [CustomerPackageBalanceDto](../Rezervise.Application/Features/Packages/Queries/GetCustomerPackageBalance/GetCustomerPackageBalanceQuery.cs) | `customerPackageId Guid`, `servicePackageId Guid`, `businessId Guid`, `customerId Guid`, `status EnumCustomerPackageStatus`, `expiresAt DateTime`, `purchasedTotal int`, `activeReservations int`, `consumed int`, `remaining int` |
| [DailySalesSummaryDto](../Rezervise.Application/Features/Sales/Queries/GetDailySalesSummary/GetDailySalesSummaryQuery.cs) | `date DateTime`, `businessId Guid`, `salesCount int`, `totalSales decimal`, `cashCollected decimal`, `cardCollected decimal`, `totalExpenses decimal`, `outstandingReceivables decimal`, `isCashOpen bool` |
| [DeactivateBusinessCommand](../Rezervise.Application/Features/Businesses/Commands/DeactivateBusiness/DeactivateBusinessCommand.cs) | `businessId Guid`, `ownerId Guid`, `deactivatedBy string?`, `reason string?` |
| [DeactivateEmployeeCommand](../Rezervise.Application/Features/Employees/Commands/DeactivateEmployee/DeactivateEmployeeCommand.cs) | `employeeId Guid`, `businessId Guid`, `ownerId Guid`, `reason string?` |
| [DeactivateServiceCommand](../Rezervise.Application/Features/Services/Commands/DeactivateService/DeactivateServiceCommand.cs) | `serviceId Guid`, `businessId Guid`, `ownerId Guid`, `deactivatedBy string?`, `reason string?` |
| [DefineServiceMaterialCommand](../Rezervise.Application/Features/Inventory/Commands/DefineServiceMaterial/DefineServiceMaterialCommand.cs) | `businessId Guid`, `ownerId Guid`, `serviceId Guid`, `productId Guid`, `quantityPerService decimal`, `unit string` |
| [DeleteAccountCommand](../Rezervise.Application/Features/Users/Commands/DeleteAccount/DeleteAccountCommand.cs) | `currentPassword string`, `reason string?` |
| [DeleteCategoryCommand](../Rezervise.Application/Features/BusinessCategories/Commands/DeleteCategory/DeleteCategoryCommand.cs) | `categoryId Guid` |
| [DeleteNotificationCommand](../Rezervise.Application/Features/Notifications/Commands/DeleteNotification/DeleteNotificationCommand.cs) | `notificationId Guid` |
| [DeleteReviewCommand](../Rezervise.Application/Features/Reviews/Commands/DeleteReview/DeleteReviewCommand.cs) | `reviewId Guid`, `userId Guid` |
| [DistrictDto](../Rezervise.Application/Common/DTOs/DistrictDto.cs) | `id int`, `name string`, `cityId int`, `isActive bool` |
| [Email](../Rezervise.Domain/ValueObjects/Email.cs) | `value string` |
| [EmployeeAccountDto](../Rezervise.Application/Common/DTOs/EmployeeAccountDto.cs) | `employeeId Guid`, `isLinked bool`, `userId Guid?`, `email string?`, `phoneNumber string?`, `role EnumUserRole?`, `accountStatus EnumAccountStatus?`, `createdAt DateTime?` |
| [EmployeeDeactivationResultDto](../Rezervise.Application/Common/DTOs/SubscriptionDtos.cs) | `employeeId Guid`, `activeEmployeeCount int`, `planMaxEmployeeCount int?`, `downgradeSuggested bool`, `message string?`, `suggestedPlan SubscriptionPlanSuggestionDto?` |
| [EmployeeDto](../Rezervise.Application/Common/DTOs/EmployeeDto.cs) | `id Guid`, `firstName string`, `lastName string`, `title string?`, `bio string?`, `profilePictureUrl string?`, `phoneNumber string`, `email string?`, `businessId Guid`, `businessName string?`, `isActive bool`, `isAvailableForBooking bool`, `deactivatedAt DateTime?`, `displayOrder int`, `canListEmployees bool`, `canManageOwnWorkingHours bool`, `canManageOwnTimeOffs bool`, `canManageOwnSpecialWorkingHours bool`, `specialWorkingHourApprovalRequired bool`, `createdAt DateTime`, `fullName string`, `displayName string` |
| [EmployeeLeaveRequest](../Rezervise.Api.Mobil/Controllers/EmployeeLeavesController.cs) | `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `type EnumTimeOffType`, `reason string?` |
| [EmployeePermissionsDto](../Rezervise.Application/Features/Employees/Queries/GetEmployeePermissions/GetEmployeePermissionsQuery.cs) | `employeeId Guid`, `isManager bool`, `canListEmployees bool`, `canCreateEmployee bool`, `canCreateEmployeeAccount bool`, `canEditAllWorkingHours bool`, `canEditOwnWorkingHours bool`, `canAddLeaveForOthers bool`, `canRequestOwnLeave bool`, `canEditOthersLeaves bool`, `canEditOwnLeaves bool`, `canEditOthersSpecialHours bool`, `canEditOwnSpecialHours bool`, `requireApprovalForOwnLeave bool`, `requireApprovalForOwnSpecialHours bool` |
| [EmployeePermissionsRequest](../Rezervise.Api.Mobil/Controllers/BusinessEmployeesController.cs) | `canListEmployees bool?`, `canManageOwnWorkingHours bool?`, `canManageOwnTimeOffs bool?`, `canManageOwnSpecialWorkingHours bool?`, `specialWorkingHourApprovalRequired bool?`, `canCreateEmployee bool?`, `canCreateEmployeeAccount bool?`, `canEditAllWorkingHours bool?`, `canAddLeaveForOthers bool?`, `canEditOthersLeaves bool?`, `canEditOthersSpecialHours bool?`, `canEditOwnLeaves bool?`, `requireApprovalForOwnLeave bool?`, `reason string?` |
| [EmployeeSpecialWorkingHourDto](../Rezervise.Application/Common/DTOs/EmployeeSpecialWorkingHourDto.cs) | `id Guid`, `employeeId Guid`, `date DateTime`, `startTime TimeSpan`, `endTime TimeSpan`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?`, `isClosed bool`, `status EnumApprovalStatus`, `approvedBy string?` |
| [EmployeeSpecialWorkingHourInput](../Rezervise.Application/Common/DTOs/EmployeeSpecialWorkingHourDto.cs) | `date DateTime`, `startTime TimeSpan`, `endTime TimeSpan`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?`, `isClosed bool` |
| [EmployeeTimeOffDto](../Rezervise.Application/Common/DTOs/EmployeeTimeOffDto.cs) | `id Guid`, `employeeId Guid`, `businessId Guid`, `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `type EnumTimeOffType`, `reason string?`, `status EnumTimeOffStatus`, `createdByUserId Guid`, `approvedBy string?`, `createdAt DateTime`, `updatedAt DateTime?` |
| [EmployeeWorkingHourDto](../Rezervise.Application/Common/DTOs/EmployeeWorkingHourDto.cs) | `id Guid`, `employeeId Guid`, `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?`, `isClosed bool`, `dayName string` |
| [EmployeeWorkingHourInput](../Rezervise.Application/Common/DTOs/WorkingHourInput.cs) | `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?` |
| [EnumAccountStatus](../Rezervise.Domain/Enums/EnumAccountStatus.cs) | `Active=0`, `Inactive=1`, `Locked=2`, `PendingVerification=3`, `Deleted=4` |
| [EnumAppointmentStatus](../Rezervise.Domain/Enums/EnumAppointmentStatus.cs) | `Pending=0`, `Confirmed=1`, `Completed=2`, `Cancelled=3`, `NoShow=4`, `Rescheduled=5` |
| [EnumApprovalStatus](../Rezervise.Domain/Enums/EnumApprovalStatus.cs) | `Pending=0`, `Approved=1`, `Rejected=2` |
| [EnumAttributionModel](../Rezervise.Domain/Enums/EnumAttributionModel.cs) | `LastNonDirectClick=0`, `FirstKnownTouch=1`, `Direct=2`, `Organic=3`, `Paid=4`, `Unknown=5` |
| [EnumBillingPeriod](../Rezervise.Domain/Enums/EnumBillingPeriod.cs) | `Monthly=0`, `Yearly=1` |
| [EnumBusinessType](../Rezervise.Domain/Enums/EnumBusinessType.cs) | `Barber=0`, `Dentist=1`, `Tattoo=2`, `Waxing=3`, `Hairdresser=4`, `NailSalon=5`, `Spa=6`, `Massage=7`, `Makeup=8`, `Piercing=9`, `Physiotherapy=10`, `HealthCenter=11`, `Psychologist=12`, `BeautyCenter=13`, `CosmeticClinic=14`, `PersonalTrainer=15`, `YogaStudio=16`, `Nutritionist=17`, `Acupuncture=18`, `Chiropractor=19`, `Optometrist=20`, `Dermatologist=21`, `Other=99` |
| [EnumCampaignChannel](../Rezervise.Domain/Enums/EnumCampaignChannel.cs) | `Instagram=0`, `MetaAds=1`, `GoogleAds=2`, `Organic=3`, `Direct=4`, `Other=5` |
| [EnumCashMovementType](../Rezervise.Domain/Enums/EnumCashMovementType.cs) | `CashIn=0`, `CashOut=1`, `CashDrop=2`, `CashRecount=3` |
| [EnumCommissionCalculationType](../Rezervise.Domain/Enums/EnumCommissionCalculationType.cs) | `ServicePercent=0`, `EmployeePercent=1`, `FixedPerService=2`, `ProductPercent=3`, `TieredPercent=4` |
| [EnumConsentChannel](../Rezervise.Domain/Enums/EnumConsentChannel.cs) | `Sms=0`, `Email=1`, `WhatsApp=2`, `Push=3` |
| [EnumConsentPurpose](../Rezervise.Domain/Enums/EnumConsentPurpose.cs) | `Transactional=0`, `Marketing=1`, `Analytics=2` |
| [EnumCustomerPackageStatus](../Rezervise.Domain/Enums/EnumCustomerPackageStatus.cs) | `Active=0`, `Expired=1`, `Exhausted=2`, `Cancelled=3` |
| [EnumDevicePlatform](../Rezervise.Domain/Enums/EnumDevicePlatform.cs) | `Android=0`, `Ios=1` |
| [EnumImportRowStatus](../Rezervise.Domain/Enums/EnumImportRowStatus.cs) | `Pending=0`, `Imported=1`, `SkippedDuplicate=2`, `Failed=3` |
| [EnumImportStatus](../Rezervise.Domain/Enums/EnumImportStatus.cs) | `Uploaded=0`, `Mapping=1`, `Approved=2`, `Processing=3`, `Completed=4`, `Failed=5` |
| [EnumInvoiceStatus](../Rezervise.Domain/Enums/EnumInvoiceStatus.cs) | `NotRequired=0`, `Pending=1`, `Queued=2`, `Invoiced=3`, `Failed=4` |
| [EnumNotificationType](../Rezervise.Domain/Enums/EnumNotificationType.cs) | `AppointmentReminder=0`, `AppointmentConfirmation=1`, `AppointmentCancellation=2`, `AppointmentReschedule=3`, `Promotional=4`, `System=5`, `ReviewRequest=6`, `BusinessVerification=7`, `AppointmentCompleted=8`, `AppointmentNoShow=9`, `PaymentReminder=10`, `PaymentConfirmation=11`, `PaymentCancellation=12`, `NewReview=13`, `FavoriteReminder=14`, `BusinessFollow=15`, `Security=16`, `NewMessage=17`, `CancellationWarning=18`, `Subscription=19`, `SpecialDay=20`, `Emergency=21`, `Report=22` |
| [EnumPaymentMethod](../Rezervise.Domain/Enums/EnumPaymentMethod.cs) | `Cash=0`, `BankCard=1`, `Transfer=2`, `Online=3`, `GiftCard=4`, `PackageCredit=5` |
| [EnumSaleItemType](../Rezervise.Domain/Enums/EnumSaleItemType.cs) | `Service=0`, `Product=1` |
| [EnumStockMovementType](../Rezervise.Domain/Enums/EnumStockMovementType.cs) | `PurchaseIn=0`, `SaleOut=1`, `ServiceConsumption=2`, `Waste=3`, `CustomerReturn=4`, `StockCountAdjustment=5`, `SupplierReturn=6` |
| [EnumSubscriptionPaymentStatus](../Rezervise.Domain/Enums/EnumSubscriptionPaymentStatus.cs) | `Pending=0`, `Paid=1`, `Failed=2`, `Refunded=3`, `PartiallyRefunded=4` |
| [EnumSubscriptionStatus](../Rezervise.Domain/Enums/EnumSubscriptionStatus.cs) | `Active=0`, `Expired=1`, `Cancelled=2`, `Trial=3`, `PastDue=4`, `Suspended=5` |
| [EnumTimeOffStatus](../Rezervise.Domain/Enums/EnumTimeOffStatus.cs) | `Pending=0`, `Approved=1`, `Cancelled=2`, `Rejected=3` |
| [EnumTimeOffType](../Rezervise.Domain/Enums/EnumTimeOffType.cs) | `Vacation=0`, `SickLeave=1`, `PersonalLeave=2`, `PublicHoliday=3`, `UnpaidLeave=4`, `Other=99` |
| [EnumTrackingEventType](../Rezervise.Domain/Enums/EnumTrackingEventType.cs) | `LinkOpened=0`, `ServiceViewed=1`, `AppointmentRequested=2`, `AppointmentConfirmed=3`, `AppointmentCompleted=4`, `PaymentReceived=5` |
| [EnumUserRole](../Rezervise.Domain/Enums/EnumUserRole.cs) | `Customer=0`, `BusinessOwner=1`, `Admin=2`, `SuperAdmin=3`, `Employee=4`, `Moderator=5`, `Support=6`, `PlatformAdmin=7`, `FinanceAdmin=8`, `SupportAgent=9`, `MarketingAdmin=10`, `ContentManager=11`, `Auditor=12`, `ReadOnlyAnalyst=13` |
| [ExecuteImportJobCommand](../Rezervise.Application/Features/Imports/Commands/ExecuteImportJob/ExecuteImportJobCommand.cs) | `importJobId Guid`, `columnMapping string` |
| [FavoriteDto](../Rezervise.Application/Common/DTOs/FavoriteDto.cs) | `id Guid`, `userId Guid`, `businessId Guid`, `businessName string?`, `businessAddress string?`, `note string?`, `addedAt DateTime` |
| [GrantFeatureOverrideCommand](../Rezervise.Application/Features/Subscriptions/Commands/GrantFeatureOverride/GrantFeatureOverrideCommand.cs) | `businessId Guid`, `featureId Guid`, `isEnabled bool`, `quotaOverride int?`, `validFrom DateTime`, `validUntil DateTime?`, `reason string?` |
| [HideReviewCommand](../Rezervise.Application/Features/Reviews/Commands/HideReview/HideReviewCommand.cs) | `reviewId Guid`, `hiddenBy string?`, `reason string?` |
| [ImportJobResultDto](../Rezervise.Application/Common/DTOs/ImportJobResultDto.cs) | `importJobId Guid`, `businessId Guid`, `sourceSystem string`, `fileName string`, `status EnumImportStatus`, `totalRows int`, `importedRows int`, `failedRows int`, `skippedRows int`, `startedAt DateTime?`, `completedAt DateTime?`, `rows List<ImportRowResultDto>` |
| [ImportRowResultDto](../Rezervise.Application/Common/DTOs/ImportJobResultDto.cs) | `rowNumber int`, `sourceRecordKey string?`, `status EnumImportRowStatus`, `errorDetails string?` |
| [JoinWaitlistCommand](../Rezervise.Application/Features/Waitlist/Commands/JoinWaitlist/JoinWaitlistCommand.cs) | `businessId Guid`, `customerId Guid`, `serviceId Guid`, `preferredEmployeeId Guid?`, `earliestDate DateTime`, `latestDate DateTime?`, `preferredTimeRange string?` |
| [LinkEmployeeAccountRequest](../Rezervise.Api.Mobil/Controllers/EmployeesController.cs) | `email string?`, `password string?` |
| [LocalityDto](../Rezervise.Application/Common/DTOs/LocalityDto.cs) | `id int`, `name string`, `districtId int`, `isActive bool` |
| [LoginCommand](../Rezervise.Application/Features/Users/Commands/Login/LoginCommand.cs) | `email string`, `password string` |
| [LoginResponse](../Rezervise.Application/Features/Users/Commands/Login/LoginCommand.cs) | `accessToken string`, `refreshToken string`, `expiration DateTime`, `userId Guid`, `email string`, `firstName string`, `lastName string`, `role string`, `languageCode string`, `pendingBusinessApproval bool` |
| [LowStockProductDto](../Rezervise.Application/Features/Inventory/Queries/GetLowStockProducts/GetLowStockProductsQuery.cs) | `id Guid`, `businessId Guid`, `sku string`, `name string`, `unit string`, `balance decimal`, `minimumStock decimal`, `shortage decimal` |
| [MarkAllAsReadCommand](../Rezervise.Application/Features/Notifications/Commands/MarkAllAsRead/MarkAllAsReadCommand.cs) | `{}` |
| [MarkAppointmentNoShowCommand](../Rezervise.Application/Features/Appointments/Commands/MarkAppointmentNoShow/MarkAppointmentNoShowCommand.cs) | `appointmentId Guid`, `userId Guid`, `changedBy string?` |
| [MarkAsReadCommand](../Rezervise.Application/Features/Notifications/Commands/MarkAsRead/MarkAsReadCommand.cs) | `notificationId Guid` |
| [MarkReengagementNotifiedCommand](../Rezervise.Application/Features/Reengagement/Commands/MarkReengagementNotified/MarkReengagementNotifiedCommand.cs) | `businessId Guid`, `customerId Guid`, `serviceId Guid`, `ruleId Guid`, `notificationId Guid?` |
| [NeighborhoodDto](../Rezervise.Application/Common/DTOs/NeighborhoodDto.cs) | `id int`, `name string`, `localityId int?`, `isActive bool` |
| [NotificationDto](../Rezervise.Application/Common/DTOs/NotificationDto.cs) | `id Guid`, `userId Guid`, `title string`, `message string`, `type EnumNotificationType`, `isRead bool`, `readAt DateTime?`, `sentAt DateTime`, `actionUrl string?`, `metadata Dictionary<string, string>` |
| [OpenCashSessionCommand](../Rezervise.Application/Features/Cash/Commands/OpenCashSession/OpenCashSessionCommand.cs) | `cashRegisterId Guid`, `openingCash decimal` |
| [PaymentInput](../Rezervise.Application/Features/Sales/Commands/CreateSale/CreateSaleCommand.cs) | `amount decimal`, `paymentMethod EnumPaymentMethod` |
| [PhoneNumber](../Rezervise.Domain/ValueObjects/PhoneNumber.cs) | `value string`, `countryCode string`, `nationalNumber string` |
| [PlanChangeResultDto](../Rezervise.Application/Common/DTOs/SubscriptionDtos.cs) | `changeType string`, `effectiveAt DateTime?`, `isScheduled bool`, `creditApplied decimal`, `chargeAmount decimal`, `currency string`, `subscription SubscriptionSummaryDto`, `payment SubscriptionPaymentDto?` |
| [PublicPageDto](../Rezervise.Application/Common/DTOs/PublicPageDto.cs) | `businessId Guid`, `businessName string`, `slug string`, `services List<PublicPageServiceDto>` |
| [PublicPageServiceDto](../Rezervise.Application/Common/DTOs/PublicPageDto.cs) | `id Guid`, `name string`, `price decimal?`, `durationMinutes int` |
| [PublishPublicPageCommand](../Rezervise.Application/Features/PublicPages/Commands/PublishPublicPage/PublishPublicPageCommand.cs) | `businessId Guid`, `slug string`, `themeSettings string?`, `isPublished bool` |
| [PurchasePackageCommand](../Rezervise.Application/Features/Packages/Commands/PurchasePackage/PurchasePackageCommand.cs) | `servicePackageId Guid`, `customerId Guid` |
| [PurchaseSubscriptionCommand](../Rezervise.Application/Features/Subscriptions/Commands/PurchaseSubscription/PurchaseSubscriptionCommandHandler.cs) | `businessId Guid`, `planId Guid`, `billingPeriod EnumBillingPeriod`, `useTrial bool` |
| [PurchaseSubscriptionResultDto](../Rezervise.Application/Common/DTOs/SubscriptionDtos.cs) | `subscription SubscriptionSummaryDto`, `payment SubscriptionPaymentDto?`, `startedTrial bool` |
| [RecordCampaignSpendCommand](../Rezervise.Application/Features/Marketing/Commands/RecordCampaignSpend/RecordCampaignSpendCommand.cs) | `campaignId Guid`, `spendDate DateTime`, `amount decimal`, `currency string`, `dataSource string` |
| [RecordStockMovementCommand](../Rezervise.Application/Features/Inventory/Commands/RecordStockMovement/RecordStockMovementCommand.cs) | `businessId Guid`, `ownerId Guid`, `productId Guid`, `movementType EnumStockMovementType`, `quantity decimal`, `unitCost decimal?`, `referenceType string?`, `referenceId Guid?`, `occurredAt DateTime?` |
| [RecordTrackingEventCommand](../Rezervise.Application/Features/Tracking/Commands/RecordTrackingEvent/RecordTrackingEventCommand.cs) | `trackingCode string?`, `slug string?`, `eventType EnumTrackingEventType`, `anonymousSessionId Guid?`, `appointmentId Guid?` |
| [ReengagementCandidateDto](../Rezervise.Application/Features/Reengagement/Queries/GetReengagementCandidates/ReengagementCandidateDto.cs) | `customerId Guid`, `serviceId Guid`, `ruleId Guid`, `lastCompletedAt DateTime`, `visitCount int`, `medianIntervalDays int?`, `suggestedMessage string`, `isConsentKnown bool` |
| [RefreshTokenCommand](../Rezervise.Application/Features/Users/Commands/RefreshToken/RefreshTokenCommand.cs) | `accessToken string`, `refreshToken string` |
| [RefreshTokenResponse](../Rezervise.Application/Features/Users/Commands/RefreshToken/RefreshTokenCommand.cs) | `accessToken string`, `refreshToken string`, `expiration DateTime` |
| [RefundPaymentCommand](../Rezervise.Application/Features/Sales/Commands/RefundPayment/RefundPaymentCommand.cs) | `paymentId Guid`, `amount decimal`, `reason string?` |
| [RegisterDeviceTokenCommand](../Rezervise.Application/Features/DeviceTokens/Commands/RegisterDeviceToken/RegisterDeviceTokenCommandHandler.cs) | `token string`, `platform EnumDevicePlatform`, `userId Guid` |
| [RegisterUserCommand](../Rezervise.Application/Features/Users/Commands/RegisterUser/RegisterUserCommand.cs) | `firstName string`, `lastName string`, `email string?`, `phoneNumber string`, `password string`, `role EnumUserRole`, `dateOfBirth DateTime?`, `cityId int?`, `districtId int?`, `languageCode string?` |
| [ReleasePackageSessionCommand](../Rezervise.Application/Features/Packages/Commands/ReleasePackageSession/ReleasePackageSessionCommand.cs) | `appointmentId Guid` |
| [RemoveFavoriteCommand](../Rezervise.Application/Features/Favorites/Commands/RemoveFavorite/RemoveFavoriteCommand.cs) | `userId Guid`, `businessId Guid` |
| [RemoveFromBlacklistCommand](../Rezervise.Application/Features/Blacklists/Commands/RemoveFromBlacklist/RemoveFromBlacklistCommand.cs) | `blacklistEntryId Guid`, `businessId Guid`, `requesterId Guid`, `reason string?` |
| [RemoveWorkingHourCommand](../Rezervise.Application/Features/WorkingHours/Commands/RemoveWorkingHour/RemoveWorkingHourCommand.cs) | `workingHourId Guid`, `businessId Guid`, `ownerId Guid` |
| [RequestSubscriptionRefundCommand](../Rezervise.Application/Features/Subscriptions/Commands/RequestSubscriptionRefund/RequestSubscriptionRefundCommandHandler.cs) | `businessId Guid`, `subscriptionId Guid?`, `paymentId Guid?` |
| [RescheduleAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/RescheduleAppointment/RescheduleAppointmentCommand.cs) | `appointmentId Guid`, `userId Guid`, `newEmployeeId Guid?`, `newAppointmentDate DateTime`, `rescheduledBy string?` |
| [ResendPhoneOtpCommand](../Rezervise.Application/Features/Users/Commands/ResendPhoneOtp/ResendPhoneOtpCommand.cs) | `phoneNumber string` |
| [ResendVerificationEmailCommand](../Rezervise.Application/Features/Users/Commands/ResendVerificationEmail/ResendVerificationEmailCommand.cs) | `email string` |
| [ReservePackageSessionCommand](../Rezervise.Application/Features/Packages/Commands/ReservePackageSession/ReservePackageSessionCommand.cs) | `customerPackageId Guid`, `serviceId Guid`, `appointmentId Guid` |
| [ReverseCommissionAccrualCommand](../Rezervise.Application/Features/Commissions/Commands/ReverseCommissionAccrual/ReverseCommissionAccrualCommand.cs) | `businessId Guid`, `ownerId Guid`, `accrualId Guid` |
| [ReviewDto](../Rezervise.Application/Common/DTOs/ReviewDto.cs) | `id Guid`, `userId Guid`, `businessId Guid`, `appointmentId Guid?`, `rating int`, `comment string`, `reviewDate DateTime`, `isVisible bool`, `userFullName string?`, `userEmail string?`, `businessName string?` |
| [SaleLineInput](../Rezervise.Application/Features/Sales/Commands/CreateSale/CreateSaleCommand.cs) | `itemType EnumSaleItemType`, `serviceId Guid?`, `productId Guid?`, `quantity decimal`, `unitPrice decimal`, `discountAmount decimal`, `taxAmount decimal`, `employeeId Guid` |
| [ServiceCategoryDto](../Rezervise.Application/Common/DTOs/ServiceCategoryDto.cs) | `id Guid`, `name string`, `description string?`, `iconUrl string?`, `colorHex string?`, `displayOrder int`, `isActive bool`, `isLeaf bool`, `parentCategoryId Guid?`, `parentCategoryName string?`, `subCategoryCount int`, `serviceCount int`, `depth int`, `subCategories List<ServiceCategoryDto>` |
| [ServiceDto](../Rezervise.Application/Common/DTOs/ServiceDto.cs) | `id Guid`, `name string`, `description string?`, `durationInMinutes int`, `serviceCategoryId Guid`, `serviceCategoryName string?`, `isActive bool`, `businessId Guid`, `businessName string?`, `businessAddress string?`, `createdAt DateTime` |
| [ServicePackageItemInput](../Rezervise.Application/Features/Packages/Commands/CreateServicePackage/CreateServicePackageCommand.cs) | `serviceId Guid`, `includedSessions int` |
| [SetClosedCommand](../Rezervise.Application/Features/WorkingHours/Commands/SetClosed/SetClosedCommand.cs) | `workingHourId Guid`, `businessId Guid`, `ownerId Guid` |
| [SetCommunicationConsentCommand](../Rezervise.Application/Features/Consents/Commands/SetCommunicationConsent/SetCommunicationConsentCommand.cs) | `businessId Guid`, `customerId Guid`, `channel EnumConsentChannel`, `purpose EnumConsentPurpose`, `isAllowed bool`, `source string`, `evidenceReference string?` |
| [SetOpenCommand](../Rezervise.Application/Features/WorkingHours/Commands/SetOpen/SetOpenCommand.cs) | `workingHourId Guid`, `businessId Guid`, `ownerId Guid` |
| [ShowReviewCommand](../Rezervise.Application/Features/Reviews/Commands/ShowReview/ShowReviewCommand.cs) | `reviewId Guid` |
| [SpecialWorkingHourDecisionRequest](../Rezervise.Api.Mobil/Controllers/BusinessSpecialWorkingHoursController.cs) | `reason string?` |
| [SubscriptionPaymentDto](../Rezervise.Application/Common/DTOs/SubscriptionDtos.cs) | `id Guid`, `businessId Guid`, `subscriptionId Guid`, `status EnumSubscriptionPaymentStatus`, `billingPeriod EnumBillingPeriod`, `netAmount decimal`, `vatRate decimal`, `vatAmount decimal`, `grossAmount decimal`, `currency string`, `periodStart DateTime`, `periodEnd DateTime`, `paidAt DateTime?`, `provider string`, `providerTransactionId string?`, `isRefund bool`, `refersToPaymentId Guid?`, `invoiceStatus EnumInvoiceStatus`, `invoiceNumber string?` |
| [SubscriptionPlanOfferDto](../Rezervise.Application/Common/DTOs/SubscriptionDtos.cs) | `planId Guid`, `planName string`, `maxEmployeeCount int`, `billingPeriod EnumBillingPeriod`, `priceId Guid`, `netAmount decimal`, `vatRate decimal`, `vatAmount decimal`, `grossAmount decimal`, `currency string`, `validFrom DateTime`, `validTo DateTime?` |
| [SubscriptionPlanSuggestionDto](../Rezervise.Application/Common/DTOs/SubscriptionDtos.cs) | `planId Guid`, `planName string`, `maxEmployeeCount int`, `monthlyGrossAmount decimal?`, `yearlyGrossAmount decimal?`, `currency string` |
| [SubscriptionRefundResultDto](../Rezervise.Application/Common/DTOs/SubscriptionDtos.cs) | `paymentId Guid`, `refundPaymentId Guid`, `refundAmount decimal`, `currency string` |
| [SubscriptionSummaryDto](../Rezervise.Application/Common/DTOs/SubscriptionDtos.cs) | `id Guid`, `businessId Guid`, `planId Guid`, `planName string`, `status EnumSubscriptionStatus`, `billingPeriod EnumBillingPeriod`, `startAt DateTime`, `trialEndsAt DateTime?`, `currentPeriodStart DateTime?`, `currentPeriodEnd DateTime?`, `cancelEffectiveAt DateTime?`, `netAmount decimal?`, `vatRate decimal?`, `grossAmount decimal?`, `currency string?`, `autoRenew bool`, `hasAccess bool` |
| [TrackingEventCountDto](../Rezervise.Application/Common/DTOs/TrackingLinkStatsDto.cs) | `eventType EnumTrackingEventType`, `count int` |
| [TrackingLinkStatsDto](../Rezervise.Application/Common/DTOs/TrackingLinkStatsDto.cs) | `linkId Guid`, `trackingCode string`, `source string`, `destinationPath string`, `totalOpens int`, `uniqueSessions int`, `eventCounts List<TrackingEventCountDto>` |
| [UnregisterDeviceTokenCommand](../Rezervise.Application/Features/DeviceTokens/Commands/UnregisterDeviceToken/UnregisterDeviceTokenCommandHandler.cs) | `token string`, `userId Guid` |
| [UpdateBusinessCommand](../Rezervise.Application/Features/Businesses/Commands/UpdateBusiness/UpdateBusinessCommand.cs) | `businessId Guid`, `ownerId Guid`, `name string`, `description string?`, `businessType EnumBusinessType`, `address Address`, `phoneNumber PhoneNumber`, `email Email`, `websiteUrl string?`, `logoUrl string?`, `categoryId Guid?` |
| [UpdateBusinessSpecialClosureCommand](../Rezervise.Application/Features/BusinessSpecialClosures/Commands/UpdateBusinessSpecialClosure/UpdateBusinessSpecialClosureCommand.cs) | `id Guid`, `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `startTime TimeSpan?`, `endTime TimeSpan?`, `reason string?` |
| [UpdateCategoryCommand](../Rezervise.Application/Features/BusinessCategories/Commands/UpdateCategory/UpdateCategoryCommand.cs) | `categoryId Guid`, `name string`, `description string?`, `iconUrl string?`, `imageUrl string?`, `displayOrder int`, `isActive bool`, `correspondingBusinessType EnumBusinessType?`, `parentCategoryId Guid?` |
| [UpdateEmployeeAccountRequest](../Rezervise.Api.Mobil/Controllers/EmployeesController.cs) | `email string?`, `password string?` |
| [UpdateEmployeeCommand](../Rezervise.Application/Features/Employees/Commands/UpdateEmployee/UpdateEmployeeCommand.cs) | `employeeId Guid`, `businessId Guid`, `ownerId Guid`, `firstName string`, `lastName string`, `title string?`, `bio string?`, `profilePictureUrl string?`, `phoneNumber string`, `email string?`, `displayOrder int` |
| [UpdateEmployeeServicesRequest](../Rezervise.Api.Mobil/Controllers/EmployeesController.cs) | `serviceIds List<Guid>` |
| [UpdateReviewCommand](../Rezervise.Application/Features/Reviews/Commands/UpdateReview/UpdateReviewCommand.cs) | `reviewId Guid`, `userId Guid`, `rating int`, `comment string` |
| [UpdateServiceCommand](../Rezervise.Application/Features/Services/Commands/UpdateService/UpdateServiceCommand.cs) | `serviceId Guid`, `businessId Guid`, `ownerId Guid`, `name string`, `description string?`, `price decimal?`, `currency string`, `durationInMinutes int`, `serviceCategoryId Guid` |
| [UpdateUserLanguageCommand](../Rezervise.Application/Features/Users/Commands/UpdateUserLanguage/UpdateUserLanguageCommand.cs) | `userId Guid`, `languageCode string` |
| [UpdateUserProfileCommand](../Rezervise.Application/Features/Users/Commands/UpdateUserProfile/UpdateUserProfileCommand.cs) | `userId Guid`, `firstName string`, `lastName string`, `email string?`, `dateOfBirth DateTime?`, `profilePictureUrl string?`, `cityId int?`, `districtId int?` |
| [UpdateWorkingHourCommand](../Rezervise.Application/Features/WorkingHours/Commands/UpdateWorkingHour/UpdateWorkingHourCommand.cs) | `workingHourId Guid`, `businessId Guid`, `ownerId Guid`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool` |
| [UserDto](../Rezervise.Application/Common/DTOs/UserDto.cs) | `id Guid`, `firstName string`, `lastName string`, `email string`, `phoneNumber string`, `role EnumUserRole`, `dateOfBirth DateTime?`, `profilePictureUrl string?`, `cityId int?`, `districtId int?`, `isEmailVerified bool`, `isPhoneVerified bool`, `createdAt DateTime`, `fullName string` |
| [VerifyEmailCommand](../Rezervise.Application/Features/Users/Commands/VerifyEmail/VerifyEmailCommand.cs) | `userId Guid`, `verificationCode string` |
| [VerifyEmailTokenCommand](../Rezervise.Application/Features/Users/Commands/VerifyEmailToken/VerifyEmailTokenCommand.cs) | `token string` |
| [VerifyPhoneOtpCommand](../Rezervise.Application/Features/Users/Commands/VerifyPhoneOtp/VerifyPhoneOtpCommand.cs) | `phoneNumber string`, `code string` |
| [WorkingHourDto](../Rezervise.Application/Common/DTOs/WorkingHourDto.cs) | `id Guid`, `businessId Guid`, `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool`, `dayName string` |
| [WorkingHourInput](../Rezervise.Application/Common/DTOs/WorkingHourInput.cs) | `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool` |
