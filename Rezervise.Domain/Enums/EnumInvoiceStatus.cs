namespace Rezervise.Domain.Enums
{
    /// <summary>Ödemesi alınmış aboneliğin fatura kuyruğu durumu.</summary>
    public enum EnumInvoiceStatus
    {
        /// <summary>Fatura gerekmiyor (ör. trial veya iade).</summary>
        NotRequired = 0,

        /// <summary>Fatura kesilmeyi bekliyor.</summary>
        Pending = 1,

        /// <summary>Faturalandırma kuyruğuna alındı.</summary>
        Queued = 2,

        /// <summary>Fatura kesildi.</summary>
        Invoiced = 3,

        /// <summary>Fatura kesilemedi.</summary>
        Failed = 4
    }
}
