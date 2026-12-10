# Enum Alanlarının Türkçe Adları

Mobil API yanıtlarında sayısal enum alanları **olduğu gibi** döner. Aynı alanın
yanına, mevcut `oldStatusName` / `newStatusName` konvansiyonuna uygun olarak
`{alanAdı}Name` biçiminde Türkçe metin alanı eklenir.

| Sayısal alan | Eklenen metin alanı | Örnek |
|---|---|---|
| `type` | `typeName` | `0` → `"Yıllık İzin"` |
| `status` | `statusName` | `1` → `"Onaylandı"` |
| `role` | `roleName` | `1` → `"İşletme Sahibi"` |
| `businessType` | `businessTypeName` | `0` → `"Berber"` |
| `paymentMethod` | `paymentMethodName` | `0` → `"Nakit"` |

## Çalışan izinleri

`EnumTimeOffType`:

| Değer | Ad |
|---|---|
| 0 (`Vacation`) | Yıllık İzin |
| 1 (`SickLeave`) | Hastalık İzni |
| 2 (`PersonalLeave`) | Mazeret İzni |
| 3 (`PublicHoliday`) | Resmi Tatil |
| 4 (`UnpaidLeave`) | Ücretsiz İzin |
| 99 (`Other`) | Diğer |

`EnumTimeOffStatus`:

| Değer | Ad |
|---|---|
| 0 (`Pending`) | Onay Bekliyor |
| 1 (`Approved`) | Onaylandı |
| 2 (`Cancelled`) | İptal Edildi |
| 3 (`Rejected`) | Reddedildi |

## Nasıl çalışır?

- `EnumDisplayNames` (`Rezervise.Application/Common/Serialization`) her enum
  değerinin Türkçe karşılığını tek yerde tutar.
- `EnumNameJsonTypeInfoResolver` yalnızca mobil API'nin JSON ayarlarına eklenir.
  Serileştirilen her nesnede enum tipindeki alanları bulur, sayısal alanı
  bozmadan yanına `{alanAdı}Name` alanını ekler. Tek kural olduğu için tüm
  DTO'ları ve iç içe listeleri kapsar.
- Aynı adda gerçek bir alan varsa (örn. `AppointmentHistoryDto.OldStatusName`)
  ikinci kez eklenmez; o alanın değeri işleyici tarafından Türkçe doldurulur.
- Yeni bir enum eklenirse `EnumDisplayNames.BuildMaps` içine karşılıkları
  yazılmalıdır. Eşleme yoksa alan boş kalmaz; enum adına düşer.

## Swagger

Mobil API'de Swagger varsayılan olarak yalnızca `Development` ortamında açıktır.
Diğer ortamlarda `Swagger:Enabled` ayarı (ortam değişkeni: `Swagger__Enabled`)
ile kontrol edilir. Şu an `true` olduğu için `Test` ortamında açıktır.

Kapatmak için sunucudaki `.env` dosyasına aşağıdaki satırı ekleyip API
container'ını yeniden oluşturmak yeterlidir; kod değişikliği gerekmez:

```text
SWAGGER_ENABLED=false
```
