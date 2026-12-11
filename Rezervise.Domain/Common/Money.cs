namespace Rezervise.Domain.Common
{
    /// <summary>
    /// Para hesaplarının tek kaynağı. Abonelik fiyatları, KDV ve iade
    /// tutarları bu sınıftaki yuvarlama kuralıyla üretilir; UI veya
    /// handler'lar kendi yuvarlamasını yapmaz.
    /// </summary>
    public static class Money
    {
        /// <summary>Ondalık hane sayısı.</summary>
        public const int Decimals = 2;

        /// <summary>Yuvarlama kuralı: yarım kuruş yukarı yuvarlanır.</summary>
        public const MidpointRounding Rounding = MidpointRounding.AwayFromZero;

        /// <summary>Varsayılan para birimi.</summary>
        public const string DefaultCurrency = "TRY";

        /// <summary>KDV oranı girilmediğinde kullanılan varsayılan (%).</summary>
        public const decimal DefaultVatRate = 20m;

        /// <summary>Tutarı 2 haneye, tek kurala göre yuvarlar.</summary>
        public static decimal Round(decimal value)
            => Math.Round(value, Decimals, Rounding);

        /// <summary>KDV hariç tutar ve orandan KDV dahil tutarı üretir.</summary>
        public static decimal GrossFromNet(decimal netAmount, decimal vatRate)
            => Round(netAmount + VatFromNet(netAmount, vatRate));

        /// <summary>KDV hariç tutar ve orandan KDV tutarını üretir.</summary>
        public static decimal VatFromNet(decimal netAmount, decimal vatRate)
            => Round(netAmount * vatRate / 100m);

        /// <summary>KDV dahil tutar ve orandan KDV hariç tutarı üretir.</summary>
        public static decimal NetFromGross(decimal grossAmount, decimal vatRate)
            => Round(grossAmount / (1m + vatRate / 100m));

        /// <summary>KDV dahil tutardan KDV tutarını üretir.</summary>
        public static decimal VatFromGross(decimal grossAmount, decimal vatRate)
            => Round(grossAmount - NetFromGross(grossAmount, vatRate));
    }
}
