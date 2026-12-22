# Çalışan İzin Enum Eşleme Tablosu

`/api/employees/{employeeId}/leaves` yanıtlarında enum alanları **sayısal** olarak
serileştirilir ve yanına `{alanAdı}Name` biçiminde Türkçe görünen ad eklenir.
Bu dosya mobil geliştirici için resmi eşleme tablosudur.

## `type` / `typeName` — `EnumTimeOffType`

| Sayısal değer | Enum üye adı | Türkçe kullanıcı arayüzü karşılığı |
|---:|---|---|
| 0 | `Vacation` | Yıllık İzin |
| 1 | `SickLeave` | Hastalık İzni |
| 2 | `PersonalLeave` | Mazeret İzni |
| 3 | `PublicHoliday` | Resmi Tatil |
| 4 | `UnpaidLeave` | Ücretsiz İzin |
| 99 | `Other` | Diğer |

## `status` / `statusName` — `EnumTimeOffStatus`

| Sayısal değer | Enum üye adı | Türkçe kullanıcı arayüzü karşılığı |
|---:|---|---|
| 0 | `Pending` | Onay Bekliyor |
| 1 | `Approved` | Onaylandı |
| 2 | `Cancelled` | İptal Edildi |
| 3 | `Rejected` | Reddedildi |

## Kaynak

Türkçe karşılıklar `Rezervise.Application/Common/Serialization/EnumDisplayNames.cs`
içindeki mevcut eşlemeden alınmıştır. Swagger şema açıklamaları
`Rezervise.Api.Shared/EnumDocumentationSchemaFilter.cs` tarafından eklenir.
Enum değerleri ve sayısal serileştirme davranışı değiştirilmemiştir.
