# Push Bildirim (Firebase Cloud Messaging) Kurulumu

## Mimari

Bildirim akışı kalıcı bir **veritabanı kuyruğu (transactional outbox)** üzerinden
yürür:

1. Üretici taraf (randevu olayları, fiyat değişikliği, mesaj hattı) bildirimi
   `IPushQueue.EnqueueAsync` ile `PushNotifications` tablosuna yazar. Kayıt
   kalıcı olduğunda çağrı döner; uygulama yeniden başlasa da bildirim kaybolmaz.
2. `PushBackgroundService` (yalnızca **Mobil** host) `IPushDispatcher` ile
   bekleyen kayıtları kiralar (lease, 2 dk) ve **FCM HTTP v1** ile gönderir.
3. Sonuç kalıcı olarak yazılır:
   - Başarı → `Sent` (FCM mesaj kimliği saklanır).
   - Geçersiz token (`UNREGISTERED`) → `InvalidToken`, cihaz kaydı pasifleştirilir.
   - Geçici hata → `Retry`, 30 sn × deneme sayısı kadar bekleyip yeniden denenir.
   - 3 denemeden sonra → `Failed` (dead-letter, `LastError` dolu).
4. Worker çökerse kira süresi dolunca kayıt yeniden alınır (en az bir kez teslim).

Sağlayıcı yapılandırılmamışsa (`Push:Enabled=false`, proje kimliği veya
service account dosyası eksik) **log modu** devrededir: kuyruk ve durum geçişleri
aynen çalışır, gönderim log'a yazılır.

## Kod tarafında hazır olanlar

- `DeviceToken` tablosu (kullanıcı başına token, unique, aktif/pasif).
- **Üyelik sırasında FCM token**: `POST /api/Auth/register` gövdesine
  `fcmToken` ve `fcmPlatform` (0=Android, 1=iOS) eklenirse cihaz kaydı da
  oluşturulur. Aynı token başka bir hesapta kayıtlıysa eski kayıt pasifleştirilir.
- `POST api/Notification/user/{userId}/device-token` — cihaz kaydı (kendi hesabı; IDOR korumalı, idempotent).
- `DELETE api/Notification/user/{userId}/device-token` — çıkışta token pasifleştirme.
- Randevu olaylarında aktif cihazlara otomatik push.
- Tablo: `PushNotifications` (migration `AddPushOutbox`), indeksler
  `IX_PushNotifications_Status_NextAttemptAtUtc` ve `IX_PushNotifications_UserId`.

## Sunucu kurulumu (üretim)

Service account anahtarı **repoya girmez**. Sunucuda `/opt/AppointMan/secrets/`
altında tutulur (`.gitignore` içinde `secrets/`):

```bash
mkdir -p /opt/AppointMan/secrets
# Firebase Console → Project Settings → Service accounts → Generate new private key
install -m 600 fcm-service-account.json /opt/AppointMan/secrets/fcm-service-account.json
```

`docker-compose.mobil.yml` dosyası bu dosyayı konteynere salt okunur bağlar
(`/app/secrets/fcm-service-account.json`) ve şu ortam değişkenlerini verir:

```
Push__Enabled=${PUSH_ENABLED:-true}
Push__ProjectId=${FCM_PROJECT_ID:-rezervise-b9fe1}
Push__ServiceAccountPath=/app/secrets/fcm-service-account.json
```

Dosya yoksa bind mount bir dizin oluşturur; `File.Exists` kontrolü başarısız
olur ve sistem log moduna düşer (uygulama başlatma hatası vermez, hata log'lanır).

## Sizin yapmanız gerekenler (üyelik + anahtarlar)

1. **Firebase projesi** → https://console.firebase.google.com (Spark planı yeterli).
2. **Mobil uygulamalar** → Android (`google-services.json`), iOS (`GoogleService-Info.plist`).
3. **iOS için APNs anahtarı** → Firebase Console → Cloud Messaging → APNs Authentication Key (.p8). Android için gerekmez.
4. **Service account anahtarı** → "Generate new private key" (yukarıdaki dosya).

## Mobil uygulama tarafı

- Uygulama açılışında FCM token alın (Android `FirebaseMessagingService`; iOS APNs→FCM).
- Üyelik: `POST /api/Auth/register` gövdesine `fcmToken` ve `fcmPlatform` ekleyin.
- Giriş sonrası ve token yenilenince: `POST /api/Notification/user/{userId}/device-token`
  body: `{ "token": "<fcm-token>", "platform": 0 }`.
- Çıkışta: `DELETE /api/Notification/user/{userId}/device-token`.

## Güvenlik notları

- Service account JSON'u bir kez bir yazışmada paylaşıldıysa Google Cloud
  Console'dan **anahtarı iptal edip yenisini** üretin (IAM → Service Accounts → Keys).
- Token değerleri log'a yazılmaz; yalnızca kullanıcı kimliği ve hata kodu loglanır.

## Bilinen sınırlar

- `Sent` kayıtları için otomatik temizlik (retention) yoktur; tablo zamanla büyür.
  Periyodik bir temizlik işi eklenmelidir.
- Tek dispatcher (Mobil host) varsayımı ile çalışır; birden fazla Mobil instance
  çalıştırılırsa kira mekanizması çift gönderimi büyük ölçüde önler ama tamamen
  garanti etmez (en az bir kez teslim).
- E-posta kuyruğu hâlâ bellek içidir; bu değişiklik yalnızca push'u kapsar.
