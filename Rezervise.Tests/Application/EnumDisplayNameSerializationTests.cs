using System.Text.Json;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Serialization;
using Rezervise.Domain.Enums;

namespace Rezervise.Tests.Application;

/// <summary>
/// API yanıtlarında sayısal enum alanları korunurken yanlarına Türkçe
/// "{alanAdı}Name" alanının eklenmesini doğrular.
/// </summary>
public class EnumDisplayNameSerializationTests
{
    private static JsonSerializerOptions Options()
    {
        // Mobil API ile aynı web varsayılanları (camelCase) + resolver.
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.TypeInfoResolverChain.Insert(0, new EnumNameJsonTypeInfoResolver());
        return options;
    }

    [Theory]
    [InlineData(EnumTimeOffType.Vacation, "Yıllık İzin")]
    [InlineData(EnumTimeOffType.SickLeave, "Hastalık İzni")]
    [InlineData(EnumTimeOffType.PersonalLeave, "Mazeret İzni")]
    [InlineData(EnumTimeOffType.PublicHoliday, "Resmi Tatil")]
    [InlineData(EnumTimeOffType.UnpaidLeave, "Ücretsiz İzin")]
    [InlineData(EnumTimeOffType.Other, "Diğer")]
    public void TimeOffType_ShouldHaveTurkishName(EnumTimeOffType value, string expected)
        => Assert.Equal(expected, EnumDisplayNames.Get(value));

    [Theory]
    [InlineData(EnumTimeOffStatus.Pending, "Onay Bekliyor")]
    [InlineData(EnumTimeOffStatus.Approved, "Onaylandı")]
    [InlineData(EnumTimeOffStatus.Cancelled, "İptal Edildi")]
    [InlineData(EnumTimeOffStatus.Rejected, "Reddedildi")]
    public void TimeOffStatus_ShouldHaveTurkishName(EnumTimeOffStatus value, string expected)
        => Assert.Equal(expected, EnumDisplayNames.Get(value));

    [Fact]
    public void Serialize_ShouldKeepNumericValues_AndAddTurkishNameFields()
    {
        var dto = new EmployeeTimeOffDto
        {
            Type = EnumTimeOffType.SickLeave,
            Status = EnumTimeOffStatus.Approved
        };

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(dto, Options()));
        var root = document.RootElement;

        Assert.Equal((int)EnumTimeOffType.SickLeave, root.GetProperty("type").GetInt32());
        Assert.Equal((int)EnumTimeOffStatus.Approved, root.GetProperty("status").GetInt32());
        Assert.Equal("Hastalık İzni", root.GetProperty("typeName").GetString());
        Assert.Equal("Onaylandı", root.GetProperty("statusName").GetString());
    }

    [Fact]
    public void Serialize_ShouldAddNameField_ForNullableEnum()
    {
        var dto = new EmployeeAccountDto
        {
            Role = EnumUserRole.BusinessOwner,
            AccountStatus = EnumAccountStatus.Active
        };

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(dto, Options()));
        var root = document.RootElement;

        Assert.Equal((int)EnumUserRole.BusinessOwner, root.GetProperty("role").GetInt32());
        Assert.Equal("İşletme Sahibi", root.GetProperty("roleName").GetString());
        Assert.Equal("Aktif", root.GetProperty("accountStatusName").GetString());
    }

    [Fact]
    public void Serialize_ShouldOmitNameField_ForNullNullableEnum()
    {
        var dto = new EmployeeAccountDto { Role = null, AccountStatus = null };

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(dto, Options()));
        var root = document.RootElement;

        Assert.False(root.TryGetProperty("roleName", out _));
        Assert.False(root.TryGetProperty("accountStatusName", out _));
    }

    [Fact]
    public void Serialize_ShouldNotDuplicate_ExistingStatusNameProperties()
    {
        var dto = new AppointmentHistoryDto
        {
            OldStatus = EnumAppointmentStatus.Pending,
            NewStatus = EnumAppointmentStatus.Confirmed,
            OldStatusName = "Beklemede",
            NewStatusName = "Onaylandı"
        };

        var json = JsonSerializer.Serialize(dto, Options());

        // Aynı adlı gerçek alan varken resolver ikinci kez eklememeli.
        Assert.Equal(1, CountOccurrences(json, "\"oldStatusName\""));
        Assert.Equal(1, CountOccurrences(json, "\"newStatusName\""));

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("Beklemede", root.GetProperty("oldStatusName").GetString());
        Assert.Equal("Onaylandı", root.GetProperty("newStatusName").GetString());
    }

    [Fact]
    public void Serialize_ShouldCoverNestedEnums_InsideCollection()
    {
        var payload = new ResultHolder
        {
            Value =
            [
                new EmployeeTimeOffDto { Type = EnumTimeOffType.Vacation, Status = EnumTimeOffStatus.Pending },
                new EmployeeTimeOffDto { Type = EnumTimeOffType.Other, Status = EnumTimeOffStatus.Rejected }
            ]
        };

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(payload, Options()));
        var items = document.RootElement.GetProperty("value").EnumerateArray().ToList();

        Assert.Equal("Yıllık İzin", items[0].GetProperty("typeName").GetString());
        Assert.Equal("Onay Bekliyor", items[0].GetProperty("statusName").GetString());
        Assert.Equal("Diğer", items[1].GetProperty("typeName").GetString());
        Assert.Equal("Reddedildi", items[1].GetProperty("statusName").GetString());
    }

    [Fact]
    public void AllMappedEnums_ShouldReturnNonEmptyText_ForEveryValue()
    {
        var enumTypes = typeof(EnumTimeOffType).Assembly.GetTypes()
            .Where(t => t.IsEnum && t != typeof(EnumServiceCategory));

        foreach (var enumType in enumTypes)
        {
            foreach (var value in Enum.GetValues(enumType))
            {
                var text = EnumDisplayNames.Get(enumType, value);
                Assert.False(string.IsNullOrWhiteSpace(text), $"{enumType.Name}.{value} için metin yok.");
            }
        }
    }

    private static int CountOccurrences(string text, string token)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(token, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += token.Length;
        }
        return count;
    }

    private sealed class ResultHolder
    {
        public List<EmployeeTimeOffDto> Value { get; set; } = [];
    }
}
