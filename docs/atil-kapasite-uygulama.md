# Atıl kapasite ve eklentiler – sunucu ve web paneli

Bu notlar yerel geliştirme içindir. Mobil istemci C0–C9 kapsam dışındadır. Rezervise.Api.Mobil, istemcilere HTTP hizmeti veren ASP.NET Core projesidir. İki API ortak kapasite denetleyicisini derler.

## İşletme ve yönetici işlemleri

- Yönetici panelinde `/subscriptions` altında katalog, plan matrisi, fiyat dönemleri ve işletmeye özel haklar bulunur. Yönetici API kökü `/api/v1/admin`. `features`, `features/{featureId}/prices`, `subscription-plans/{planId}/features` ve `businesses/{businessId}/features` üzerinden durumu okuyun. İşletme altında `feature-overrides`, `feature-overrides/{id}/revoke`, `addons`, `addons/{id}/cancel`, `featured`, `discovery` ve `review-replies/{id}/remove` kullanılır.
- İşletme paneli `/owner/addons` üzerinden eklenti ve kullanım yönetimine, `/owner/capacity` üzerinden günlük işlemlere erişir. İşletme API kökü `/api/v1/owner/businesses/{businessId}`. GET ile `features`, `features/usage` ve `addons` okunur. PUT `features/{code}/preference` işletme tercihini değiştirir. DELETE `addons/{id}` dönem sonu iptalini planlar. POST `addons/{id}/restore` planlanan iptali geri alır.
- Sunucu API kökü `/api/v2`. Önceki `/api` yolları korunur. GET `features`, `features/catalog`, `features/usage`, `subscription/addons`, `subscription/addons/catalog` ve `subscription/me/payments` üyelik ve kullanım bilgisini verir. Değişiklikler için PUT `features/{code}/preference`, POST `subscription/addons`, DELETE `subscription/addons/{id}`, POST `subscription/addons/{id}/revert-cancel` ve PUT `subscription/addons/{id}/quantity` kullanılır. İşletme kimliğini ilgili sözleşmeye göre sorguda veya gövdede iletin. Kimlik tek başına yetki vermez.

### Örnek satın alma

```http
POST /api/v1/owner/businesses/11111111-1111-1111-1111-111111111111/addons
Content-Type: application/json
Idempotency-Key: 257e1c9d-0897-4654-a007-40888070025d

{"featureCode":"SMS_REMINDER","billingPeriod":0,"quantity":1}
```

Aynı satın alma yeniden denenirken aynı anahtarı ve aynı gövdeyi kullanın. Kimlik doğrulama bilgileri örnekten çıkarılmıştır. Panel yanıtının kısaltılmış hali aşağıdadır.

```json
{"data":{"addOn":{"featureCode":"SMS_REMINDER","quantity":1},"payment":{}}}
```

Aylık dönem 0, yıllık dönem 1 değerini alır. Abonelik ve eklenti dönemleri eşleşmelidir. Fiyatlar satın alma anında saklanır. Net tutar ve KDV her satır için ayrı hesaplanır. Başlangıç fiyatlarının KDV oranı %20 olarak yapılandırılmıştır. Yönetici anında iptal seçeneği orantılı iade içindir. Adet artışında kalan süre için orantılı fark tahsil edilir. Azalış bir sonraki başarılı yenilemede uygulanır. Müşteriden randevu ücreti alınmaz. Taslak satış işletmenin iç kaydıdır.

### Deneme ve paketler

Etkin abonelikte işletme başına her özellik bir kez denenebilir. `Trials:<KOD>:Days` varsayılan olarak 7 gündür. 14 günü seçmek için 14, devre dışı bırakmak için 0 kullanın. Kotalı özelliklerde `Trials:<KOD>:Credits` varsayılanı 10 olup 1–100 aralığı ve özellik kotasıyla sınırlıdır. Deneme bitiminde otomatik ücret alınmaz.

Doluluk, iletişim, sadakat, operasyon, finans ve tüm eklentiler paketlerinde yalnızca satın alınabilen satırlar ücretlendirilir. Toplam, satırların vergili fiyatları toplamıdır. Ek paket indirimi yoktur. İşletme güncel teklifi onaylar. Aynı isteğin tekrarında aynı anahtarı kullanın. Satın alınan eklentiler ayrı ayrı iptal edilebilir.

## Kapasite API dizini

Aşağıdaki yollar sunucu için `/api/v2/`, panel için `/api/v1/owner/capacity/` köküne eklenir. Süslü parantezli alanlar URL parçasıdır. JSON işaretli tipler istek gövdesidir. Kalan alanlar sorgu parametresidir. Alan adları JSON içinde camelCase kullanır. Tarihleri UTC olarak gönderin. Tam tipler ve şemalar her API projesinin Swagger belgesindedir. Panel başarı yanıtı `data`, sunucu kapasite yanıtı `value` alanını kullanır.

| Yöntem ve yol | Girdiler | İşlev |
|---|---|---|
| `GET offers` | Guid businessId | Denemeleri, paket içeriklerini ve fiyatları döndürür. |
| `POST offers/trials/{code}` | Guid businessId | Özelliğin denemesini başlatır. |
| `POST offers/packages/{code}` | Guid businessId, JSON `{version, confirm: true}`, `Idempotency-Key` | Onaylı paketi satın alır. |
| `PUT recurring-series/{id}` | Guid businessId, JSON `{appointmentId, startsAt, following}` | Seçili randevuyu ve istenirse sonrakileri taşır. Her tarih için sonuç döner. |
| `GET policy/blacklist` | Guid businessId | Kısıtlanan müşterileri listeler. |
| `POST policy/blacklist/{id}/remove` | Guid businessId, JSON `{text}` | Gerekçeyle kısıtlamayı kaldırır. |
| `POST walkin/{id}/book` | Guid businessId, JSON `{employeeId, startsAt}` | Sıradaki kişi için randevu oluşturur. |
| `GET reports/openings` | Guid businessId, int offset (0–7) | Seçilen gündeki boşlukları ve tahmini geliri gösterir. |
| `GET reports/margins` | Guid businessId, DateTime? from, DateTime? to | İade ve komisyon sonrası hizmet tutarlarını gösterir. |
| `GET referrals` | Guid businessId | İşletmenin davetlerini listeler. |
| `POST referrals` | Guid businessId, JSON ReferralInput input | Ödül tahakkuk ettirmeden daveti kaydeder. |
| `GET recurring-series/settings` | Guid businessId | Yeniden randevu öneri ayarlarını listeler. |
| `PUT recurring-series/settings` | Guid businessId, JSON RebookingSettings input | Yeniden randevu öneri ayarlarını değiştirir. |
| `POST appointments/{id}/rebook-proposal` | Guid businessId, Guid id | Tamamlanan randevu için süreli öneri oluşturur. |
| `POST rebook-proposals/{id}/accept` | Guid id | Randevu önerisini müşteri adına kabul eder. |
| `GET pricing/quote` | Guid businessId, Guid serviceId, Guid employeeId, DateTime date | Randevu öncesi fiyatı hesaplar. |
| `GET pricing/rules` | Guid businessId | Fiyat kurallarını listeler. |
| `POST pricing/rules` | Guid businessId, JSON PriceInput input | Yeni fiyat kuralı ekler. |
| `PUT pricing/rules/{id}` | Guid businessId, Guid id, JSON PriceInput input | Kuralın yeni sürümünü oluşturur. |
| `DELETE pricing/rules/{id}` | Guid businessId, Guid id | Fiyat kuralını kaldırır. |
| `GET resources` | Guid businessId, DateTime? date | Kaynakları ve günün rezervasyonlarını listeler. |
| `GET resources/availability` | Guid businessId, DateTime date | Günlük kaynak doluluğunu gösterir. |
| `POST resources` | Guid businessId, JSON ResourceInput input | Kaynak ve hizmet gereksinimi ekler. |
| `PUT resources/{id}` | Guid businessId, Guid id, JSON ResourceInput input | Kaynak kapasitesini günceller. |
| `DELETE resources/{id}` | Guid businessId, Guid id | Kaynağı kaldırır. |
| `PUT services/{id}/group-capacity` | Guid businessId, Guid id, JSON int capacity | Hizmetin grup kapasitesini belirler. |
| `GET walkin/queue` | Guid businessId | Sırayı ve ortalama beklemeyi listeler. |
| `POST walkin/entries` | Guid businessId, JSON WalkInInput input | Sıraya ekler. |
| `POST walkin/{id}/call` | Guid businessId, Guid id | Sıra durumunu değiştirir. |
| `POST walkin/{id}/complete` | Guid businessId, Guid id | Sıra durumunu değiştirir. |
| `POST walkin/{id}/cancel` | Guid businessId, Guid id | Sıra durumunu değiştirir. |
| `GET recurring-series` | Guid businessId | Randevu serilerini listeler. |
| `POST recurring-series` | Guid businessId, JSON SeriesInput input, `Idempotency-Key` başlığı | En fazla on iki randevu oluşturur ve atlananları döndürür. |
| `POST recurring-series/{id}/pause` | Guid businessId, Guid id | Seri durumunu değiştirir. |
| `POST recurring-series/{id}/resume` | Guid businessId, Guid id | Seri durumunu değiştirir. |
| `POST recurring-series/{id}/cancel` | Guid businessId, Guid id | Seri durumunu değiştirir. |
| `DELETE recurring-series/{id}` | Guid businessId, Guid id | Gelecek randevuları iptal eder. |
| `GET businesses/{businessId}/appointment-policy` | Guid businessId | Randevu politikasını getirir. |
| `PUT businesses/{businessId}/appointment-policy` | Guid businessId, JSON AppointmentPolicyInput input | Randevu politikasını kaydeder. |
| `GET customers/{userId}/reliability` | Guid businessId, Guid userId | Müşterinin işletmedeki güvenilirliğini gösterir. |
| `GET customers/lookup` | Guid businessId, string phone | Misafir geçmişini telefonla sorgular. |
| `POST appointments/{id}/draft-sale` | Guid businessId, Guid id | İşletme içi taslak satış açar. |
| `POST reviews/{id}/reply` | Guid id, JSON TextBody body | İşletme yorum yanıtı. |
| `PUT reviews/{id}/reply` | Guid id, JSON TextBody body | İşletme yorum yanıtı. |
| `DELETE reviews/{id}/reply` | Guid id | İşletme yorum yanıtı. |
| `GET waitlist/entries` | Guid businessId, EnumWaitlistEntryStatus? status | Bekleme listesini görüntüler. |
| `GET waitlist/offers` | Guid businessId | Bekleme listesini görüntüler. |
| `GET waitlist/settings` | Guid businessId | Bekleme listesini görüntüler. |
| `PUT waitlist/settings` | Guid businessId, JSON WaitlistSettings input | Otomatik teklif ayarlarını değiştirir. |
| `POST waitlist/offers/{id}/decline` | Guid id | Müşteri kendisine gelen teklifi reddeder. |
| `GET reports/occupancy` | Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days | Kapasite ve performans özeti. |
| `GET reports/no-show` | Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days | Kapasite ve performans özeti. |
| `GET reports/revenue` | Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days | Kapasite ve performans özeti. |
| `GET reports/heatmap` | Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days | Kapasite ve performans özeti. |
| `GET reports/channels` | Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days | Kapasite ve performans özeti. |
| `GET reports/forecast` | Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days | Kapasite ve performans özeti. |
| `GET messaging/settings` | Guid businessId | Mesajlaşma bilgilerini getirir. |
| `GET messaging/templates` | Guid businessId | Mesajlaşma bilgilerini getirir. |
| `GET messaging/logs` | Guid businessId | Mesajlaşma bilgilerini getirir. |
| `PUT messaging/settings` | Guid businessId, JSON MessageSettings input | Hatırlatma kanallarını ayarlar. |
| `POST messaging/templates` | Guid businessId, JSON TemplateInput input | Kanal şablonunu kaydeder. |
| `POST messaging/test-send` | Guid businessId, JSON ChannelBody body | İşletme sahibine test mesajı gönderir. |
| `POST messaging/stop` | Guid businessId, JSON ChannelBody body | Kendi kanal iznini geri alır. |
| `GET reviews/{id}/reply` | Guid id | Yorum yanıtını okur. |
| `POST appointments/{id}/confirm` | Guid id, JSON `{"token":"…"}` | Randevuyu teyit eder. |
| `POST appointments/{id}/decline` | Guid id, JSON `{"token":"…"}` | Randevuyu reddeder. |

Ek sunucu yolları arasında GET `businesses/search`, POST `waitlist/entries`, POST `waitlist/offers/{id}/accept` ve POST `consent/set` yer alır. Teklif kabulü ve seri oluşturma için her mantıksal işlemde ayrı bir `Idempotency-Key` kullanın.

### Bekleme listesi örneği

```http
PUT /api/v2/waitlist/settings?businessId=11111111-1111-1111-1111-111111111111
Content-Type: application/json

{"autoOffer":true,"maxCandidates":5,"offerTtlMinutes":10,"priorityRule":"FIFO"}
```

Öncelik seçenekleri başvuru sırası için `FIFO`, son tamamlanan ziyaret için `Recent`, randevu anında geçerli paket için `Package`, güvenilirlik puanı için `Reliability`. Eşitlikte başvuru sırası kullanılır. Otomasyon kapalıyken manuel akış kullanılabilir. Süresi geçen teklifleri tarama aralığı beş dakikadır.

| HTTP | Anlam ve işlem |
|---|---|
| 400 | Alanları ve tarih aralığını düzeltin. |
| 401 | Oturumu yenileyin. |
| 403 | `FEATURE_NOT_ENABLED` için etkin hakkı, `FORBIDDEN` için işletme ve rol yetkisini kontrol edin. |
| 404 | Kayıt bulunamadı. |
| 409 | `FEATURE_QUOTA_EXCEEDED` için dönem kullanımını okuyun. `CONFLICT` için kaydı veya müsaitliği yenileyin. |
| 429 | Tekrar denemeden önce bekleyin. |

## Kurulum ve işletim

1. EF migration sırası `AddFeatureEntitlementsAndAddOns`, `CapacityAndCustomerWorkflows`, `RebookingAndAddOnIntegrity`, `WaitlistPriority`, `20261216121754_CapacityReliabilityAndSettlement`, `20261216123407_TrialAndMessagingLimits`. `WaitlistPriority` eski işletmelere FIFO atar. Geçişten önce mesajlarda 256 UTF-16 birimini aşan `ProviderId`, 30 birimi aşan `Status` ve aynı randevudaki mükerrer etkin satışları denetleyin. Bu durumlarda geçiş verileri silmeden durur. Üretim öncesi yedekten oluşturulmuş bir kopyada ödeme satırlarını, geçmiş fiyatları ve işletme haklarını karşılaştırın.
2. FeatureSeed, SMS özelliği oluşturulduğunda mevcut olan işletmelere LegacyPremiumCodes listesindeki 11 özellik için 12 aylık geçiş hakkı tanımlar. Bu seçim geçmiş kullanım verisine dayanmaz. Kurumsal plan başlangıçta gelişmiş raporlama, otomatik bekleme listesi ve 500 SMS hakkı alır.
3. Harici gönderim için `Messaging:Enabled` varsayılan olarak kapalıdır. HTTPS bağlantı kökü `Messaging:PublicBaseUrl` ile belirlenir. Gizli ayar deposunda `Messaging:Netgsm` altında Username, Password, Header ve `Messaging:WhatsApp` altında Version, PhoneId, Token, Template kullanılır. Sağlayıcı belgeleri [Netgsm](https://www.netgsm.com.tr/dokuman/) ve [Meta](https://developers.facebook.com/docs/graph-api/reference/whats-app-business-hsm/) üzerinden incelenebilir. Test ortamında benzetim sonucu gerçek teslimat kanıtı sayılmaz.
4. `/confirm/{token}`, `/cancel/{token}` ve `/rebook/{token}` için GET onay ekranı açar. POST işlemi uygular. Belirteçleri günlüklerde saklamayın. Otomatik yeniden randevu için işletme tercihi yanında ayrı müşteri izni gerekir. Pazarlama izni tek başına yeterli değildir.
5. Yayın öncesi gerçek sağlayıcı test hesabında gönderme, ret ve izin geri çekme senaryolarını doğrulayın. Önerilen beş işletmelik iki haftalık pilotta özellik reddi, kota kullanımı, teslimat, boş saatlerin dolması ve randevuya gelmeme oranlarını izleyin. Bu çalışma kapsamında pilot veya yayın yapılmadı.

### Gönderim ve teslimat

Giden iletilerin şifreli içeriğini okuyabilmek için Data Protection anahtarlarını kalıcı tutun ve işleyici örnekleri arasında paylaşın. Bütçe sınırı kullanırken `Messaging:UnitCost:Sms` ve `Messaging:UnitCost:WhatsApp` için pozitif TL değerleri tanımlayın. Geçici retlerde test dışı iletiler 5 ve 10 dakika sonra yeniden denenebilir. Sonucu belirsiz gönderimler `Unknown` durumunda kalır. Otomatik iptal için teslimat doğrulaması gerekir.

Sağlayıcı olaylarını uyarlayan ağ geçidi `POST /api/v2/messaging/receipts` adresine `channel` (Sms veya WhatsApp), `providerId` ve `status` (Delivered, Failed veya STOP) gönderir. `X-Receipt-Time` Unix saniyesidir ve en fazla 300 saniye sapabilir. `X-Receipt-Signature` için sırasıyla zaman başlığını, kanalı, sağlayıcı kimliğini ve durumu tek LF ile birleştirin. Sona LF eklemeyin. UTF-8 baytlarını en az 32 karakterlik `Messaging:ReceiptSecret` ile HMAC-SHA256 kullanarak imzalayın ve onaltılık biçimde gönderin. Bu sözleşme sağlayıcıların ham bildirimlerini doğrudan kabul etmez.

## Davranış ve doğrulama sınırları

- Açılış tahminleri gelir garantisi vermez. Hizmet marjı diğer işletme giderlerini kapsamaz. Kimlik doğrulaması gerektiren `/health/capacity` üzerinden işleyici durumunu kontrol edin.
- Aynı hizmet, çalışan ve zaman aralığındaki grup rezervasyonları kalan koltukları paylaşabilir. `GET /api/appointments/available-slots` sorgusunda `groupSize` kullanın. Kaynaklar rezervasyon anında yeniden denetlenir. Herkese açık sayfa önümüzdeki yedi gündeki ilk uygun zamanı arar.
- Aktif randevu sınırında bir seri tek yer kullanır. Duraklatma mevcut randevuları iptal etmez. Seri taşıma kısmen başarılı olabilir. Tekrar denemeden önce başarısız tarihleri kontrol edin.
- Çalışan izni veya işletme kapanışı değişince bekleme listesi yeniden değerlendirilebilir. E-posta ve bildirim kuyruğu kabulü teslimat kanıtı değildir.
- 30 günlük 10.000 randevulu rapor senaryosu bellek içi testtir. Üretim SQL gecikmesini ölçmez. Gerçek ödeme, harici teslimat ve üretim verisiyle geçiş ayrıca doğrulanmalıdır.
