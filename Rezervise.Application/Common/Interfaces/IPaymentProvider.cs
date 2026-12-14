namespace Rezervise.Application.Common.Interfaces
{
    /// <summary>Ödeme sağlayıcısına gönderilen çekim isteği.</summary>
    public sealed record PaymentChargeRequest(
        Guid BusinessId,
        Guid SubscriptionId,
        decimal Amount,
        string Currency,
        string OrderReference,
        string? Description = null);

    /// <summary>Ödeme sağlayıcısına gönderilen iade isteği.</summary>
    public sealed record PaymentRefundRequest(
        Guid BusinessId,
        Guid SubscriptionId,
        string? ProviderTransactionId,
        decimal Amount,
        string Currency,
        string OrderReference);

    /// <summary>Sağlayıcı çağrısının sonucu. Hata akışı istisna değil sonuçtur.</summary>
    public sealed class PaymentProviderResult
    {
        public bool IsSuccess { get; init; }
        public string? TransactionId { get; init; }
        public string? Reference { get; init; }
        public string? ErrorCode { get; init; }
        public string? ErrorMessage { get; init; }

        public static PaymentProviderResult Success(string? transactionId = null, string? reference = null)
            => new() { IsSuccess = true, TransactionId = transactionId, Reference = reference };

        public static PaymentProviderResult Failure(string errorCode, string errorMessage)
            => new() { IsSuccess = false, ErrorCode = errorCode, ErrorMessage = errorMessage };

        public static PaymentProviderResult NotConfigured()
            => Failure(
                PaymentProviderErrors.NotConfigured,
                "Ödeme sağlayıcısı yapılandırılmadı. Merchant bilgileri tanımlandığında işlem yapılabilir.");
    }

    /// <summary>Ödeme sağlayıcısı hata kodları.</summary>
    public static class PaymentProviderErrors
    {
        public const string NotConfigured = "PROVIDER_NOT_CONFIGURED";
        public const string Declined = "PROVIDER_DECLINED";
        public const string Transport = "PROVIDER_TRANSPORT_ERROR";
    }

    /// <summary>
    /// Ödeme sağlayıcısı soyutlaması. Somut uygulama Masterpass'tir.
    /// Merchant bilgileri yoksa üretim ortamlarında <see cref="IsConfigured"/>
    /// false döner ve çağrılar <see cref="PaymentProviderErrors.NotConfigured"/>
    /// ile sonuçlanır. Geliştirme/test ortamlarında bilgiler gelene kadar
    /// ödeme ve iade işlemleri başarılı kabul edilir (simülasyon).
    /// </summary>
    public interface IPaymentProvider
    {
        /// <summary>Sağlayıcı adı (kayıtlarda kullanılır).</summary>
        string Name { get; }

        /// <summary>Ödeme işlemi yapılabilir mi? (gerçek merchant bilgileri veya ortam simülasyonu)</summary>
        bool IsConfigured { get; }

        Task<PaymentProviderResult> ChargeAsync(
            PaymentChargeRequest request,
            CancellationToken cancellationToken = default);

        Task<PaymentProviderResult> RefundAsync(
            PaymentRefundRequest request,
            CancellationToken cancellationToken = default);
    }
}
