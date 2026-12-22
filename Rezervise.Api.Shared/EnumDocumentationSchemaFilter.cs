using Microsoft.OpenApi;
using Rezervise.Domain.Enums;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Rezervise.Api.Shared;

/// <summary>
/// İzin enum'larının sayısal API sözleşmesini ve Türkçe görünen ad eşlemesini
/// Swagger şema açıklamasına ekler. Sayısal serileştirme davranışı değişmez.
/// </summary>
public sealed class EnumDocumentationSchemaFilter : ISchemaFilter
{
    private const string TimeOffTypeDoc =
        "Sayısal değer korunur; yanıtta ayrıca `typeName` alanı döner.\n\n" +
        "| Değer | Üye | Türkçe görünen ad |\n" +
        "|---|---|---|\n" +
        "| 0 | Vacation | Yıllık İzin |\n" +
        "| 1 | SickLeave | Hastalık İzni |\n" +
        "| 2 | PersonalLeave | Mazeret İzni |\n" +
        "| 3 | PublicHoliday | Resmi Tatil |\n" +
        "| 4 | UnpaidLeave | Ücretsiz İzin |\n" +
        "| 99 | Other | Diğer |";

    private const string TimeOffStatusDoc =
        "Sayısal değer korunur; yanıtta ayrıca `statusName` alanı döner.\n\n" +
        "| Değer | Üye | Türkçe görünen ad |\n" +
        "|---|---|---|\n" +
        "| 0 | Pending | Onay Bekliyor |\n" +
        "| 1 | Approved | Onaylandı |\n" +
        "| 2 | Cancelled | İptal Edildi |\n" +
        "| 3 | Rejected | Reddedildi |";

    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema target)
            return;

        if (context.Type == typeof(EnumTimeOffType))
            target.Description = TimeOffTypeDoc;
        else if (context.Type == typeof(EnumTimeOffStatus))
            target.Description = TimeOffStatusDoc;
    }
}
