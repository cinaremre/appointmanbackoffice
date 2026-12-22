namespace Rezervise.Domain.Enums
{
    /// <summary>
    /// Çalışan izin talebinin türü. API sözleşmesinde sayısal değer korunur;
    /// yanıtlarda ayrıca <c>typeName</c> alanı Türkçe görünen adı taşır.
    /// </summary>
    public enum EnumTimeOffType
    {
        /// <summary>0 - Yıllık İzin</summary>
        Vacation = 0,

        /// <summary>1 - Hastalık İzni</summary>
        SickLeave = 1,

        /// <summary>2 - Mazeret İzni</summary>
        PersonalLeave = 2,

        /// <summary>3 - Resmi Tatil</summary>
        PublicHoliday = 3,

        /// <summary>4 - Ücretsiz İzin</summary>
        UnpaidLeave = 4,

        /// <summary>99 - Diğer</summary>
        Other = 99
    }
}
