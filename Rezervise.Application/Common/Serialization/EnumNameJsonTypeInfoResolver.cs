using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Rezervise.Application.Common.Serialization;

/// <summary>
/// Serileştirilen her nesnede enum tipindeki alanlar için, sayısal alanı
/// bozmadan yanına <c>{AlanAdı}Name</c> biçiminde Türkçe metin alanı ekler.
/// Örnek: <c>type</c> (0) yanında <c>typeName</c> ("Yıllık İzin").
/// Adlandırma, mevcut <c>oldStatusName</c>/<c>newStatusName</c> konvansiyonuyla
/// aynıdır. Zaten aynı adla gerçek bir alan varsa (örn. AppointmentHistoryDto)
/// yeniden eklenmez; o alanın değeri handler tarafından doldurulur.
/// </summary>
public sealed class EnumNameJsonTypeInfoResolver : IJsonTypeInfoResolver
{
    private const string Suffix = "Name";
    private readonly DefaultJsonTypeInfoResolver _inner = new();

    public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
    {
        var info = _inner.GetTypeInfo(type, options);
        if (info is null || info.Kind != JsonTypeInfoKind.Object)
            return info;

        foreach (var property in info.Properties.ToArray())
        {
            var enumType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (!enumType.IsEnum || property.Get is null)
                continue;

            var targetName = options.PropertyNamingPolicy?.ConvertName(property.Name + Suffix)
                             ?? property.Name + Suffix;

            // Aynı adı taşıyan gerçek bir alan varsa (örn. oldStatusName) dokunma.
            if (info.Properties.Any(p => string.Equals(p.Name, targetName, StringComparison.OrdinalIgnoreCase)))
                continue;

            var getter = property.Get;
            var nameProperty = info.CreateJsonPropertyInfo(typeof(string), targetName);
            nameProperty.Get = target =>
            {
                var raw = getter(target);
                return EnumDisplayNames.Get(enumType, raw);
            };
            nameProperty.ShouldSerialize = static (_, value) => value is not null;

            info.Properties.Add(nameProperty);
        }

        return info;
    }
}
