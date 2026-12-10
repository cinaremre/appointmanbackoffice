# Hesap Güvenliği, Seed ve Hız Sınırı Sertleştirmesi

Bu belge, mobil API ile backoffice host'unun ortak güvenlik davranışını ve
dağıtım sırasında uyulması gereken adımları özetler.

## 1. Ortak giriş politikası

Mobil (`/api/Auth/login`) ve backoffice (`/api/v1/admin/auth/login`) girişleri
`Rezervise.Application.Common.Security.LoginAccessPolicy` sınıfını kullanır.
Parola doğrulanmadan önce şu sıra uygulanır:

1. `AccountStatus == Locked` → `Auth.AccountLocked`
2. `AccountStatus != Active` (Inactive, PendingVerification, Deleted) → `Auth.AccountDisabled`
3. Süreli kilit (`LockoutEndUtc > now`) → `Auth.AccountLocked`

Başarısız parola denemeleri aynı eşik ve süre ile kaydedilir; başarılı giriş
sayacı ve süreli kilidi temizler. Böylece iki host aynı hesap hakkında aynı
kararı verir.

## 2. Ortamlar ve seed

Demo/örnek veri **yalnızca** `Development` ve `Test` ortamlarında yüklenir.
`Production`, `Staging` ve bilinmeyen ortam adlarında seed çalışmaz.

Mobil compose dosyası ortam adını `.env` üzerinden okur:

```text
ASPNETCORE_ENVIRONMENT=Test
ALLOWED_HOSTS=apiapp.rezervise.com;104.247.163.45;127.0.0.1;localhost
```

Ters proxy arka uca giderken `Host` başlığını değiştiriyorsa proxy'nin
gönderdiği değer de listeye eklenmelidir; aksi halde Kestrel `400 Invalid
Hostname` döner.

Backoffice compose dosyası `Production` olarak kalır. Prod'a geçerken
`ASPNETCORE_ENVIRONMENT=Production` yapılır; seed artık çalışmaz.

### İlk üretim yöneticisi

Demo seed kapalıyken ilk yönetici ayrı ve denetlenebilir bir adımla oluşturulur.
Dağıtım ortamının secret deposunda aşağıdaki değerler bir kez verilir:

```text
InitialAdmin__FirstName=...
InitialAdmin__LastName=...
InitialAdmin__Email=...
InitialAdmin__PhoneNumber=+905XXXXXXXXX
InitialAdmin__Password=<guclu-parola>
```

Kurallar:

- Adım yalnızca Development/Test dışında çalışır.
- Zaten bir `SuperAdmin`, `Admin` veya `PlatformAdmin` varsa tekrar çalışmaz.
- Parola `PasswordPolicy` ile doğrulanır, BCrypt ile hash'lenir ve loglanmaz.
- Oluşturma işlemi `AdminAuditLogs` tablosuna `InitialAdminProvisioned`
  aksiyonuyla yazılır.
- Kurulum tamamlandıktan sonra `InitialAdmin__Password` dağıtım
  yapılandırmasından kaldırılmalıdır.

## 3. Sırlar

`.env` dosyası `.gitignore` içindedir ve takipten çıkarılmıştır. Dağıtım
değerleri yalnızca sunucudaki `.env` veya bir secret store üzerinden verilir;
repoya yazılmaz.

Git geçmişinde görünen eski `SA_PASSWORD`, `JWT_SECRET` ve
`GRAFANA_ADMIN_PASSWORD` değerleri yanmış kabul edilmelidir. Rotasyon sonrası:

- Mevcut JWT access/refresh token'ları geçersiz olur; kullanıcılar yeniden giriş yapar.
- SQL Server `sa` parolası ve bağlantı dizeleri güncellenir.
- Yeni değerler hiçbir zaman commit edilmez.

## 4. Hız sınırı

Backoffice API'de:

- Genel sınır `GlobalLimiter` olarak uygulama düzeyinde bağlanır (varsayılan 120/dk).
- Giriş ucu `BackOfficeAuth` politikasıyla ayrıca sınırlanır (varsayılan 5/dk).
- Aşımda `429 Too Many Requests` ve `Retry-After` döner.
- İstemci ayrımı oturum açmışsa kullanıcı, değilse ters proxy'nin ilettiği
  gerçek IP üzerinden yapılır. `ForwardedHeaders:KnownIPNetworks` yalnızca
  güvenilen proxy ağlarını içerir.

Mobil API'de de aynı `X-Forwarded-For` / `X-Forwarded-Proto` güven modeli
kullanılır; böylece Apache arkasında tüm istemciler tek IP gibi görünmez.
