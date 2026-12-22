using Rezervise.Application.Common.Serialization;
using Rezervise.Domain.Enums;

namespace Rezervise.Tests.Application;

/// <summary>
/// Açılmayan izin enum'larının sayısal sözleşmesi sabit kalmalıdır; mevcut
/// Türkçe görünen adlar korunur. Mobil istemci bu değerlere göre çalışır.
/// </summary>
public class TimeOffEnumContractTests
{
    [Theory]
    [InlineData(0, EnumTimeOffType.Vacation, "Yıllık İzin")]
    [InlineData(1, EnumTimeOffType.SickLeave, "Hastalık İzni")]
    [InlineData(2, EnumTimeOffType.PersonalLeave, "Mazeret İzni")]
    [InlineData(3, EnumTimeOffType.PublicHoliday, "Resmi Tatil")]
    [InlineData(4, EnumTimeOffType.UnpaidLeave, "Ücretsiz İzin")]
    [InlineData(99, EnumTimeOffType.Other, "Diğer")]
    public void TimeOffType_ShouldKeepNumericValueAndTurkishDisplayName(
        int numericValue, EnumTimeOffType value, string displayName)
    {
        Assert.Equal(numericValue, (int)value);
        Assert.Equal(numericValue, Convert.ToInt32(value));
        Assert.Equal(displayName, EnumDisplayNames.Get(value));
    }

    [Theory]
    [InlineData(0, EnumTimeOffStatus.Pending, "Onay Bekliyor")]
    [InlineData(1, EnumTimeOffStatus.Approved, "Onaylandı")]
    [InlineData(2, EnumTimeOffStatus.Cancelled, "İptal Edildi")]
    [InlineData(3, EnumTimeOffStatus.Rejected, "Reddedildi")]
    public void TimeOffStatus_ShouldKeepNumericValueAndTurkishDisplayName(
        int numericValue, EnumTimeOffStatus value, string displayName)
    {
        Assert.Equal(numericValue, (int)value);
        Assert.Equal(numericValue, Convert.ToInt32(value));
        Assert.Equal(displayName, EnumDisplayNames.Get(value));
    }

    [Fact]
    public void TimeOffEnums_ShouldContainExactlyDocumentedValues()
    {
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 99 },
            Enum.GetValues<EnumTimeOffType>().Select(v => (int)v).OrderBy(v => v).ToArray());
        Assert.Equal(new[] { 0, 1, 2, 3 },
            Enum.GetValues<EnumTimeOffStatus>().Select(v => (int)v).OrderBy(v => v).ToArray());
    }
}
