# Rezervise BackOffice — Kullanım Kılavuzu

> Bu kılavuz, Rezervise web yönetim panelinin (BackOffice) son kullanıcı perspektifinden açıklamasıdır. Panel iki ayrı yüzden oluşur:
> - **Yönetici (Admin) paneli** — platform ekibi: işletmeler, kategoriler, hizmetler, kullanıcılar, randevular, abonelikler/özellikler, finans, pazarlama, işler ve denetim.
> - **İşletme sahibi (Owner) paneli** — işletme sahibinin kendi işletmesine ait günlük işlemleri.
>
> Aynı uygulama, giriş yapan kullanıcının rolüne göre iki farklı menü gösterir. Mobil uygulamadaki müşteri/çalışan akışları için ayrı kılavuza bakınız: [mobil-kullanim-kilavuzu.md](mobil-kullanim-kilavuzu.md).

---

## İçindekiler

1. [Genel bakış ve roller](#1-genel-bakış-ve-roller)
2. [Giriş ve oturum](#2-giriş-ve-oturum)
3. [Rol ve izin matrisi](#3-rol-ve-izin-matrisi)
4. [Yönetici paneli](#4-yönetici-paneli)
   - [4.1 Dashboard](#41-dashboard)
   - [4.2 İşletmeler](#42-işletmeler)
   - [4.3 Kategoriler](#43-kategoriler)
   - [4.4 Hizmetler](#44-hizmetler)
   - [4.5 Kullanıcılar](#45-kullanıcılar)
   - [4.6 Randevular](#46-randevular)
   - [4.7 Abonelikler ve Özellikler](#47-abonelikler-ve-özellikler)
   - [4.8 Finans](#48-finans)
   - [4.9 Pazarlama](#49-pazarlama)
   - [4.10 İşler](#410-i̇şler)
   - [4.11 Audit Log](#411-audit-log)
5. [İşletme sahibi (owner) paneli](#5-işletme-sahibi-owner-paneli)
   - [5.1 Dashboard](#51-dashboard)
   - [5.2 İşletme Bilgileri](#52-işletme-bilgileri)
   - [5.3 Hizmetler](#53-hizmetler)
   - [5.4 Çalışanlar](#54-çalışanlar)
   - [5.5 Onaylar](#55-onaylar)
   - [5.6 Özel Çalışma Takvimi](#56-özel-çalışma-takvimi)
   - [5.7 Randevular](#57-randevular)
   - [5.8 Kapasite Merkezi](#58-kapasite-merkezi)
   - [5.9 Eklentiler](#59-eklentiler)
   - [5.10 Finans](#510-finans)
   - [5.11 Stok ve Paketler](#511-stok-ve-paketler)
   - [5.12 Yorumlar](#512-yorumlar)
6. [Kapasite merkezi alt modülleri](#6-kapasite-merkezi-alt-modülleri)
7. [Özellik ve hak sistemi (özet)](#7-özellik-ve-hak-sistemi-özet)
8. [Önemli notlar ve bilinen sınırlar](#8-önemli-notlar-ve-bilinen-sınırlar)

---

## 1. Genel bakış ve roller

Rezervise BackOffice, iki ana kullanıcı grubuna hizmet eder:

| Grup | Menü | Kapsam |
|---|---|---|
| Platform ekibi (admin roller) | Yönetici menüsü | Tüm platform |
| İşletme sahibi (BusinessOwner) | İşletme menüsü | Yalnızca kendi işletmesi |

Menü öğeleri, kullanıcının rolüne bağlı **izne (permission)** göre gösterilir veya gizlenir. Görünürlük yalnızca kullanıcı deneyimi içindir; nihai yetki denetimi her zaman sunucuda yapılır.

**Roller (12):** `SuperAdmin`, `PlatformAdmin`, `FinanceAdmin`, `SupportAgent`, `MarketingAdmin`, `ContentManager`, `Auditor`, `ReadOnlyAnalyst`, `Admin`, `BusinessOwner`, `Employee`, `Moderator`, `Support` (son ikisi kullanıcı etiketi olarak yer alır).

---

## 2. Giriş ve oturum

- `/login` sayfasında e-posta ve parola ile giriş yapılır.
- Oturum token'ı tarayıcı `sessionStorage`'ında tutulur; sayfa yenilense bile oturum sürer.
- Üst çubukta giriş yapan kullanıcının e-postası ve rol etiketi görünür; sağdaki çıkış simgesiyle oturum kapatılır.
- Menü (çekmece) mobilde geçicidir; sayfa geçişinde otomatik kapanır.

---

## 3. Rol ve izin matrisi

İzinler iki kümeye ayrılır: **platform izinleri** (`business.read`, `subscription.update`, …) ve **owner izinleri** (`owner.dashboard`, `owner.employees`, …).

| Rol | Ana yetkiler |
|---|---|
| **SuperAdmin** | Her şey (tüm izinler) |
| **PlatformAdmin** | Tüm platform izinleri |
| **Admin** | İşletme, kategori, hizmet, kullanıcı, randevu, abonelik, finans, bildirim, pazarlama, rapor, denetim (tümü + `feature.manage`/`feature.override`) |
| **FinanceAdmin** | Abonelik/özellik okuma, finans, rapor, işletme, denetim, işler |
| **SupportAgent** | İşletme okuma, randevu okuma/iptal, kullanıcı okuma, bildirim, işler |
| **MarketingAdmin** | Pazarlama, rapor, işletme, denetim |
| **ContentManager** | Kategori ve hizmet CRUD |
| **Auditor** | Salt okunur: denetim, işletme, randevu, kullanıcı, finans, abonelik, stok, paket, pazarlama, bildirim |
| **ReadOnlyAnalyst** | Rapor, işletme, randevu, abonelik (salt okunur) |
| **BusinessOwner** | Yalnızca owner portal izinleri (kendi işletmesi) |

**Öne çıkan izinler:**

| İzin | Anlam |
|---|---|
| `feature.manage` | Özellik kataloğu oluştur/düzenle |
| `feature.override` | İşletmeye özellik istisnası (override) tanımla |
| `business.approve` | İşletme onaylama / kapatma talebi onaylama |
| `business.suspend` | Askıya alma / tekrar aktifleştirme |
| `user.manage` | Kullanıcı kilitleme/açma/oturum sonlandırma |
| `service.bulk_update` | Toplu hizmet işlemi |

---

## 4. Yönetici paneli

### 4.1 Dashboard

**Amaç:** Platformun genel durumunu tek ekranda gösterir. Salt okunur.

**Görünen kartlar (9):**

- Toplam İşletme
- Aktif İşletme
- Askıdaki İşletme
- Yeni Kayıt (30 gün)
- Toplam Randevu
- Tamamlanan Randevu
- İptal Oranı (%)
- No-Show Oranı (%)
- MRR (aylık tekrarlayan gelir, TL)

Hiçbir yazma işlemi yoktur; tüm değerler API'den gelir.

---

### 4.2 İşletmeler

**Amaç:** Platformdaki tüm işletmeleri listelemek, filtrelemek, onaylamak ve tek işletmeyi yönetmek.

#### 4.2.1 Liste

- **Durum sekmeleri:** Tümü, Aktif, Askıda, Kapalı, Kapatma Talebi, Onay Bekleyen (filtre URL'de saklanır; geri/ileri ve paylaşılan bağlantı korunur).
- **Arama:** işletme adıyla (gecikmeli ~400 ms).
- **Tablo:** İşletme Adı (detay bağlantısı), Durum, Şehir, Puan, Kayıt Tarihi.
- **Satır eylemi:** "Detay"; "Onayla" (yalnız `PendingApproval` ve onay izni varsa).

#### 4.2.2 İşletme detayı

- Başlık = işletme adı, "Listeye Dön", durum rozeti.
- **Durum eylemleri** (izne ve duruma bağlı):
  - "Onayla" — onay bekleyen işletme
  - "Kapatma Talebini Onayla" — kapatma talebi olan işletme
  - "Askıya Al" — aktif işletme
  - "Aktifleştir" — askıda/kapalı işletme
- **Sekmeler:** "Genel" ve "Audit Geçmişi".
  - Genel: Şehir, Sahip, Çalışan Sayısı, Aktif Hizmet Sayısı, Son Randevu Sayısı, Kayıt Tarihi, (varsa) Kapatma Talebi ve Kapatılma Tarihi, Açıklama.
  - Audit: Tarih, Aktör, Aksiyon, Gerekçe.
- **"Bilgileri Düzenle":** işletme adı (≥3 karakter) ve açıklama (≤1000 karakter).

**Kurallar:** Durum eylemleri (askıya alma/aktifleştirme/onaylama/kapatma onayı) **zorunlu gerekçe** ister ve denetim kaydına yazılır. Onaylama sahibine hoş geldin bildirimi gönderir; askıya alma yeni rezervasyon görünürlüğünü etkiler; kapatma onayı yeni rezervasyonları durdurur.

---

### 4.3 Kategoriler

**Amaç:** Hizmet kategorisi ağacını (hiyerarşik) yönetmek.

- **"Yeni Kategori"** (oluşturma izni).
- Ağaç listesi: kategori adı, Aktif/Pasif rozeti, "Sıra · Çocuk kategori sayısı".
- **Satır eylemleri:** "Alt Kategori Ekle", "Düzenle", "Taşı", "Arşivle", "Kullanım".
- **Taşı:** hedef üst kategori seçilir (kök seviye dahil); düğümün kendi alt ağacı hedef olarak sunulmaz (döngü önleme).
- **Arşivle:** gerekçeli onay; kategori aktif çocuk içeriyorsa sunucu reddeder (409).
- **Kullanım:** "Bu kategoride N işletme kayıtlı."

**Kurallar:** kategori adı 2–100 karakter; görüntü sırası yalnız sayısal.

---

### 4.4 Hizmetler

**Amaç:** Hizmetleri görüntüleme/düzenleme ve toplu işlemler.

- **"Toplu İşlem"** (toplu güncelleme izni).
- **Filtreler:** arama ve durum (Tümü/Aktif/Pasif), URL ile eşitlenir.
- **Tablo:** Hizmet Adı, İşletme, Fiyat, Süre (dk), Durum.
- **Satır eylemi:** "Düzenle" (ad, fiyat, süre).

**Toplu işlem sihirbazı (4 adım):**

1. **İşlem Türü:** Pasifleştir / Aktifleştir / Kategori Değiştir (hedef kategori kimliği).
2. **Servis ID'leri:** GUID listesi (boşluk/virgül/noktalı virgül ayrımı; tekilleştirilir; "N benzersiz ID algılandı").
3. **Önizleme:** `dryRun` ile "N kayıt işleme alınacak" ve geçersiz ID'ler.
4. **Sonuç:** durum, başarılı/başarısız sayısı, hata raporu.

**Kurallar:** hizmet adı 2–100 karakter; fiyat ondalık (örn. 250.50); süre 5–1440 dakika tam sayı. 2000'den fazla ID sunucu tarafından reddedilir (409).

---

### 4.5 Kullanıcılar

**Amaç:** Kullanıcıları listelemek, profilleri görmek ve hesap düzeyi yönetim eylemleri yapmak.

- **Filtreler (Filtrele ile):** arama (ad), e-posta, hesap durumu (Aktif/Aktif Değil).
- **Tablo:** Ad Soyad, E-posta, Rol, Durum (Locked/Active), Son Giriş.
- **Satır eylemleri:**
  - "Detay" — Profil (iletişim, rol, durum, son giriş, kayıt), "Sahip Olunan İşletmeler", "Çalışan Pozisyonları".
  - Yönetim (yalnız `user.manage`): "Kilitle"/"Aç", "Oturumları Sonlandır".

**Kurallar:** Tüm yönetim eylemleri zorunlu gerekçe ister ve denetim kaydına yazılır. Parola/hash değerleri hiçbir ekranda gösterilmez.

---

### 4.6 Randevular

**Amaç:** Platform genelinde randevuları görüntüleme, iptal etme ve çakışma sorgulama.

- **Filtreler:** durum, başlangıç/bitiş tarihi, işletme ID, "Temizle".
- **Tablo:** Tarih, İşletme, Çalışan, Hizmet, Durum, Notlar.
- **Satır eylemleri:** "Detay" (randevu bilgisi + geçmiş), "İptal".
- **Çakışma Sorgusu:** işletme ID + tarih → "Çakışma", "Mesai Dışı", "İzin", "İşletme Kapalı" türleriyle tablo.

**Kurallar:** iptal gerekçeli onay ister; iptal geri alınamaz ve denetim kaydına yazılır. Domain kuralları sunucuda uygulanır (400/409 hataları kullanıcıya gösterilir).

---

### 4.7 Abonelikler ve Özellikler

**Amaç:** Abonelik planları, özellik kataloğu, plan matrisi, fiyatlar ve işletme bazlı özellik yönetimi. Platformun **gelir ve entitlement merkezi** burasıdır.

#### 4.7.1 Plan listesi ve oluşturma

- Plan tablosu: Plan Adı, Fiyat, Dönem (Aylık/Yıllık), Aktif, Özellik Sayısı.
- **"Plan Oluştur":** ad (≥3 karakter), fiyat, faturalandırma dönemi, plana dahil özellikler (checkbox + opsiyonel kota).

#### 4.7.2 FeaturePanel — dört sekme

1. **Özellikler** — özellik kataloğu. Gruplara göre kart/liste; her özellik için "Temel/Eklenti/Devre dışı" rozeti, aktif işletme sayısı, "Fiyatlar" ve "Düzenle" bağlantıları. "Yeni özellik" ile kod, ad, açıklama, grup, simge, sıra, tür (Temel/Eklenti), birim (Yok/Mesaj/Randevu/Çalışan), kota, aktiflik ve "işletme kapatabilir" ayarları. **Temel (core) özellikler kapatılamaz/konfigüre edilemez.**
2. **Plan matrisi** — satır özellik, sütun plan; her hücrede aç/kapat anahtarı + kota alanı. Tek istekte tüm matris kaydedilir. Temel özellikler plan başına kapatılamaz.
3. **Fiyatlandırma** — seçili eklentinin fiyat geçmişi (aylık/yıllık net, KDV, geçerlilik). "Yeni fiyat ekle" ile dönem, net, KDV ve başlangıç. **Fiyat geçmişi silinmez; her değişiklik yeni satır açar.**
4. **Gelir** — aylık tekrarlayan net gelir (MRR), eklenti başına aktif/ödeyen işletme, deneme/istisna sayısı, kredi kullanımı, iptal planı, mesaj maliyeti. "Değişiklik geçmişi" denetim sayfasına gider.

#### 4.7.3 İşletme bazlı erişim

- İşletme ID (GUID) girilip "Getir" ile aktif abonelik ve override kayıtları yüklenir.
- **İşletme özellikleri (BusinessFeatures):** efektif durum + kaynak (Hak yok/Temel/Plan/Eklenti/Yönetici/İşletme tercihi), kota çubuğu, add-on ekleme, add-on iptali (dönem sonu / hemen + orantılı iade), keşifte öne çıkarma (featured), davet raporu, yorum yanıtı kaldırma, istisna (override) kaldırma.
- **Yeni Override:** özellik, açık/kapalı, kota (ops.), başlangıç/bitiş, **zorunlu gerekçe**.

**Kurallar:** add-on'u hemen iptal etme yalnızca yöneticiye açıktır ve orantılı iade üretir. Her override/moderasyon gerekçe ister ve denetim kaydına yazılır.

---

### 4.8 Finans

**Amaç:** Platform finansının salt okunur izlenmesi. (Düzeltmeler/iadeler domain komutlarıyla başka yerden yapılır.)

**Altı sekme:** Satışlar, Tahsilatlar, İadeler, Kasa, Giderler, Komisyonlar.

- Ortak filtre: İşletme ID (boş = tümü); tarih aralığı (satış/tahsilat/iade/gider).
- Kasa sekmesi: Kasa Durumu (Açık/Kapalı); Komisyonlar: Prim Durumu (Tahakkuk/Ödenmiş/Ters Çevrildi) + Çalışan ID.
- Satışlar sekmesi özet satırı: "Filtre kapsamındaki toplam ciro".
- Kasa "Fark" sütunu işaretli (pozitif yeşil, negatif kırmızı, kapanmamışsa "Kapanmadi").

---

### 4.9 Pazarlama

**Amaç:** Kampanya, bekleme listesi ve geri çağırma izleme.

- Ortak filtre: İşletme ID (opsiyonel).
- **Kampanyalar:** kanal ve aktiflik filtresi; tablo (Kampanya, Kanal, Durum, Harcama, Atfedilen Randevu); "Performans" diyaloğu (ROAS).
- **Bekleme Listesi:** kartlar (Aktif Kayıt, Bekleyen Teklif, Kabul Edilen, Süresi Dolan, Yeniden Doldurulan Slot, Kaybedilen Slot); "Kurtarılan Kapasite" tablosu.
- **Geri Çağırma:** durum filtresi; tablo (Müşteri, İşletme, Durum, Tetiklenme, Dönüşen Randevu).

---

### 4.10 İşler

**Amaç:** Sistem sağlığı, veri içe aktarma işleri ve başarısız işlemler.

- **Sağlık kartları:** Sistem Durumu, Bekleyen İş, İşlenen İş, Başarısız İş (veri 30 saniye taze kabul edilir).
- **Sekmeler:**
  - **İşler:** Kaynak Sistem, Durum, Toplam Satır, Aktarılan, Başarısız Satır, Başlangıç, Bitiş; "Detay".
  - **Başarısız:** başarısız işler + "Başarısız Satır Örnekleri (ilk 50)".
- **İş detayı:** kaynak + durum, işletme, satır özeti, satır sonuçları (ilk 200).

---

### 4.11 Audit Log

**Amaç:** Yönetim eylemlerinin denetim kaydını incelemek.

- **Filtreler (Filtrele/Temizle):** Aktör ID, İşletme ID, Varlık Tipi, Başlangıç, Bitiş.
- **Tablo:** Tarih, Aktör, Rol, Varlık, İşlem, İşletme.
- **Detay:** varlık tipi/kimliği, aktör (rolüyle), işletme, tarih, **gerekçe**, korelasyon kimliği, IP, "Önceki Değerler" ve "Yeni Değerler" (JSON). Hassas alanlar sunucuda maskelenir.

---

## 5. İşletme sahibi (owner) paneli

Tüm owner sayfalarında üstte **"İşletme"** seçici bulunur (tek işletme varsa otomatik seçilir ve kilitlenir). Tüm çağrılar `/api/v1/owner` kökünden, seçilen işletme kapsamıyla yapılır.

### 5.1 Dashboard

- **İşletme seçici** ve **gün seçici** (varsayılan bugün).
- **Günlük Randevu Özeti:** Bugünkü Randevular, Tamamlanan, İptaller, Gelmeyen (NoShow), Doluluk Oranı.
- `ADVANCED_REPORTING` açıksa kompakt **Analiz** bloğu.
- **Etkin eklentiler · Kullanılan kredi** kartı.
- **Günlük Satış Özeti:** Satış Sayısı, Toplam Satış, Net Nakit/Kart Tahsilat, Gider Toplamı, Bekleyen Alacak, Kasa (Açık/Kapalı).

Salt okunur; tek işletmede seçici devre dışıdır.

### 5.2 İşletme Bilgileri

- Durum rozeti ve işletme adı.
- Salt okunur alanlar: Şehir, Puan, Aktif Hizmet Sayısı, Çalışan Sayısı, Bugünkü Randevu, Randevu Tamponu, Kayıt Tarihi, Açıklama.
- **"Bilgileri Düzenle":** işletme adı (≥3), açıklama (≤1000), randevu tamponu (0–240 dk).

### 5.3 Hizmetler

- Filtre: arama, aktiflik; tablo: Hizmet, Fiyat, Süre, Durum.
- "Düzenle" (ad ≥2, fiyat ondalık, süre tam sayı).

### 5.4 Çalışanlar

- İki sekme: **Çalışanlar** ve **İzin İstekleri**.
- **Çalışanlar:** Ad Soyad (+ unvan), Telefon, E-posta, Durum, Yetkiler ("N açık yetki"). Eylemler: "Yetkiler", "İzin Ekle".
- **Yeni Çalışan:** ad, soyad, unvan, telefon, e-posta, isteğe bağlı giriş hesabı (hesap e-postası + ≥6 karakter parola).
- **Yetkiler:** 13 izin onay kutusu (aşağıda), opsiyonel gerekçe, "Yetkileri Kaydet".
- **İzin İstekleri:** durum filtresi; Onayla/Reddet (bekleyen), Düzenle/İptal (bekleyen/onaylı).

**13 çalışan izni:**

1. Çalışan listesini görüntüleme
2. Kendi çalışma saatlerini düzenleme
3. Kendi izin talebini oluşturma
4. Kendi izinlerini düzenleme
5. Kendi özel çalışma saatlerini düzenleme
6. Kendi özel saat değişikliği onaya düşsün
7. Kendi izin talebi onaya düşsün
8. Çalışan ekleme
9. Çalışan hesabı oluşturma
10. Tüm çalışanların saatlerini düzenleme
11. Başka çalışan adına izin ekleme
12. Başka çalışanın izinlerini düzenleme
13. Başka çalışanın özel saatlerini düzenleme

**İzin türleri:** Yıllık İzin, Hastalık İzni, Kişisel İzin, Resmi Tatil, Ücretsiz İzin, Diğer. Sahip tarafından oluşturulan izin doğrudan onaylıdır. Onay, o günlerde yeni randevuyu engeller.

### 5.5 Onaylar

Merkezi onay kuyruğu:

- **İzin Talepleri** (yalnız bekleyen): Çalışan, Başlangıç, Bitiş, Gerekçe, Durum → Onayla/Reddet.
- **Özel Çalışma Saati Talepleri** (bekleyen): Çalışan, Tarih, Saatler (veya "Kapalı"), Durum → Onayla/Reddet.

Gerekçeli onay diyaloğu; onay, müsaitliğe kayıt ekler; ret devre dışı bırakır.

### 5.6 Özel Çalışma Takvimi

- Ay ızgaralı takvim (Pzt–Paz); özel saati olan günler renkli ve rozetli (bekleyen uyarı rengi).
- Gün seçilince sağda çalışan başına saatler / "Kapalı" / mola bilgisi.
- Durum filtresi: Tümü/Beklemede/Onaylandı/Reddedildi. Salt okunur.

### 5.7 Randevular

- Filtreler: durum (Tümü/Pending/Confirmed/Completed/Cancelled/NoShow), başlangıç/bitiş tarihi, "Temizle".
- Tablo: Tarih, Müşteri (kayıtlıysa GUID + güvenilirlik rozeti; misafirse ad), Çalışan, Hizmet, Durum, Randevu bilgisi (seri rozeti, grup boyutu, final fiyat, taşıma formu, taslak satış butonu), Notlar.
- Satır eylemi: "İptal" (zorunlu gerekçe).

### 5.8 Kapasite Merkezi

Kapsamlı kapasite/randevu yönetim merkezi (kaydırılabilir sekme çubuğu). Alt modüller ayrıntılı olarak **Bölüm 6**'da. Kilitli (satın alınmamış) eklentiler "· Kilitli" rozeti ve "Eklentiler" yönlendirmesi gösterir.

### 5.9 Eklentiler

Eklenti mağazası ve abonelik/fatura yönetimi. Sekmeler: **Mağaza, Özellikler, Kullanım, Faturalar, Paketler ve denemeler**.

- **Mağaza:** plan toplamı, satın alınan eklentiler (adet değiştir, dönem sonu iptal/iptali geri al), katalog kartları (Satın al/Yönet), satın alma diyaloğu.
- **Özellikler/Kullanım:** özellik anahtarı (switch) ve kota kullanımı (%80/%95/%100 uyarıları).
- **Faturalar:** fatura listesi (kalemler, KDV, toplam, iade).
- **Paketler ve denemeler:** denemeler (her eklenti bir kez) ve eklenti paketleri (Doluluk, İletişim, Müşteri sadakati, Operasyon, Finans, Tüm eklentiler).

**Kurallar:** satın alma için aktif abonelik gerekir; kota uyarıları %80'de başlar; add-on satın almada idempotency anahtarı otomatik üretilir.

### 5.10 Finans

Salt okunur finansal veri. Sekmeler:

- **Satışlar:** tarih filtresi; Tarih, Genel Toplam, Durum.
- **Tahsilatlar:** ödeme türü (Tahsilat/İade); Tarih, Satış, Ödeme Yöntemi (Nakit/Kart/Havale/Online/Hediye/Paket), Tutar, Tür.
- **Kasa:** durum filtresi; Açılış, Kapanış, Açılış Nakit, Beklenen, Sayılan, Fark, Durum.

### 5.11 Stok ve Paketler

Salt okunur. Sekmeler:

- **Ürünler:** SKU, Ürün, Satış Fiyatı, Min Stok, Bakiye (kritik seviyede uyarı rengi), Durum.
- **Hareketler:** ürün filtresi; Tür (Giriş/Çıkış/Düzeltme), Miktar, Birim Maliyet, Referans, Tarih.
- **Paketler:** Müşteri, Paket, Alım/Bitiş Tarihi, Durum (Aktif/Tükendi/Süresi Doldu), Alınan/Tüketilen/Rezerve/Kalan Hak.

### 5.12 Yorumlar

- Tablo: Müşteri, Yanıt (yalnız `REVIEW_REPLY` açıkken ve yorum yayındayken), Puan, Yorum, Görünürlük (Yayında/Gizli), Tarih.
- Yanıt düzenleyici: "Yanıtla"/"Düzenle"/"Kaldır".

---

## 6. Kapasite merkezi alt modülleri

Kapasite merkezi (Owner → Kapasite) şu sekmeleri içerir; parantez içindekiler gereken eklentiyi belirtir.

| Sekme | Gereken eklenti | İçerik |
|---|---|---|
| **Kapasite merkezi** | `ADVANCED_REPORTING` | Boş süre, olası gelir, teyit bekleyen, hareketsiz müşteri; boşluklarda "bekleme listesini incele" ve "indirim tanımla" |
| **Politika** | (her zaman açık) | Randevu politikası metni + no-show eşiği + otomatik kara liste + taslak satış; misafir geçmişi; kara liste incelemesi |
| **Teyit ve mesajlar** | (SMS/WhatsApp eklentisi) | Ücretsiz-kanal-önce, aylık limitler, kanal anahtarları, otomatik iptal, şablon editörü, test gönder, gönderim logu |
| **Bekleme listesi** | `WAITLIST_AUTOMATION` (otomatik teklif) | Otomatik teklif, öncelik kuralı, maks aday, teklif süresi; kayıt ve teklif listesi |
| **Analiz** | `ADVANCED_REPORTING` | Doluluk/heatmap/marj raporları, CSV indir, müşteri metrikleri, indirim performansı |
| **Fiyatlar** | `DYNAMIC_PRICING` | Fiyat kuralları, çakışma uyarısı, önizleme (liste − indirim = final) |
| **Seriler** | `RECURRING_APPOINTMENTS` | Tekrarlayan randevu oluştur (sıklık, tekrar), yeniden rezervasyon ayarı, duraklat/devam/iptal, taşı |
| **Davetler** | (her zaman açık) | Davet kodu kaydet ve listele |
| **Kaynaklar** | `RESOURCE_CAPACITY` | Kaynak (oda/koltuk/ekipman) ekle, kapasite, günlük takvim, devre dışı bırak/kaldır |
| **Gruplar** | `GROUP_BOOKINGS` | Hizmet başına kişi kapasitesi |
| **Sıra** | `WALKIN_QUEUE` | Walk-in kuyruğu: sıraya al, çağır/tamamla/iptal, ortalama bekleme, randevuya dönüştür |

---

## 7. Özellik ve hak sistemi (özet)

Her modül bir **özellik kodu** ile temsil edilir. İşletmenin erişim kararı şu öncelikle verilir:

1. Yönetici istisnası (override)
2. Satın alınmış eklenti (add-on)
3. Plan içeriği
4. Çekirdek (core) varsayılanı
5. Aksi halde kapalı

İşletme, hakkı olan opsiyonel bir özelliği kapatabilir (faturalama devam eder); çekirdek kapatılamaz. Tam özellik listesi ve fiyatlar için mobil kılavuzun **Bölüm 2**'sine bakınız.

**Yönetici tarafında:** "Abonelikler" sayfasından özellik kataloğu, plan matrisi, fiyatlar ve işletme istisnaları yönetilir; "Gelir" sekmesi MRR'yi gösterir.

**Owner tarafında:** "Eklentiler" sayfasından mağaza, özellik anahtarı, kullanım, faturalar ve deneme/paket yönetimi yapılır.

---

## 8. Önemli notlar ve bilinen sınırlar

- **Admin menüsünde "Stok & Paketler" ve "Bildirimler" girdileri** tanımlıdır ancak bu iki sayfanın **admin tarafında ekranı/rotası yoktur**; ilgili işlevler yalnızca owner panelinde mevcuttur (Stok ve Paketler → Owner → Stok; bildirimler kullanıcıya mobil uygulama üzerinden ulaşır). Bu girdilere tıklanınca uygulama ana sayfaya döner.
- **Finans ve Stok & Paketler owner sayfaları salt okunurdur**; düzeltme (stok hareketi, satış, iade, kasa açma/kapama) işletmenin kendi günlük iş akışında (mobil) yapılır.
- **Kritik işlemler** (askıya alma, onaylama, override, kullanıcı kilidi, iptal) **zorunlu gerekçe** ister ve **Audit Log**'a yazılır.
- **Fiyat geçmişi silinmez**; her değişiklik yeni satır açar. Yıllık fiyat = aylık × 10, KDV %20 (başlangıç değerleri; yönetici değiştirebilir).
- **Eklenti hemen iptali + orantılı iade** yalnızca yöneticiye açıktır; işletme sahibi yalnızca dönem sonu iptal edebilir.
- **Platform yalnızca işletmeden plan/eklenti ücreti alır**; müşteriden kapora/ceza/tahsilat yoktur. Kasa/satış modülleri işletmenin iç muhasebesidir.
