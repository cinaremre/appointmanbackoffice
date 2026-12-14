using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Rezervise.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Services
{
    /// <summary>
    /// Masterpass ödeme sağlayıcısı. Merchant bilgileri (MERCHANT_ID,
    /// API_KEY, SECRET, BASE_URL) tanımlanana kadar gerçek çağrı yapılmaz.
    /// Geliştirme/test ortamlarında merchant bilgileri gelene kadar ödeme ve
    /// iade işlemleri başarılı kabul edilir (simülasyon); diğer ortamlarda
    /// <c>PROVIDER_NOT_CONFIGURED</c> döner. Hiçbir akış istisna atıp sistemi
    /// düşürmez.
    /// </summary>
    public class MasterpassPaymentProvider : IPaymentProvider
    {
        /// <summary>Kayıtlarda kullanılan sağlayıcı adı.</summary>
        public const string ProviderName = "Masterpass";

        private const string MerchantIdKey = "MERCHANT_ID";
        private const string ApiKeyKey = "API_KEY";
        private const string SecretKey = "SECRET";
        private const string BaseUrlKey = "BASE_URL";

        /// <summary>Ödeme simülasyonunun açık olduğu test ortamı adı.</summary>
        private const string TestEnvironmentName = "Test";

        private static readonly HttpClient HttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        private readonly IConfiguration _configuration;
        private readonly IHostEnvironment _environment;
        private readonly ILogger<MasterpassPaymentProvider> _logger;

        public MasterpassPaymentProvider(
            IConfiguration configuration,
            IHostEnvironment environment,
            ILogger<MasterpassPaymentProvider> logger)
        {
            _configuration = configuration;
            _environment = environment;
            _logger = logger;
        }

        public string Name => ProviderName;

        /// <summary>
        /// Merchant bilgileri tam mı? Geliştirme/test ortamında bilgiler eksikse
        /// ödeme simüle edildiğinden işlem yapılabilir kabul edilir.
        /// </summary>
        public bool IsConfigured => HasCredentials || ShouldSimulate;

        private bool HasCredentials
            => !string.IsNullOrWhiteSpace(MerchantId)
               && !string.IsNullOrWhiteSpace(ApiKey)
               && !string.IsNullOrWhiteSpace(Secret)
               && !string.IsNullOrWhiteSpace(BaseUrl);

        /// <summary>
        /// Development/Test ortamında merchant bilgileri yoksa işlem simüle
        /// edilir. Production/Staging ve bilinmeyen ortamlarda simülasyon kapalıdır.
        /// </summary>
        private bool ShouldSimulate
            => !HasCredentials
               && (_environment.IsDevelopment()
                   || string.Equals(
                       _environment.EnvironmentName,
                       TestEnvironmentName,
                       StringComparison.OrdinalIgnoreCase));

        private string? MerchantId => ReadSetting(MerchantIdKey, "Payment:Masterpass:MerchantId");
        private string? ApiKey => ReadSetting(ApiKeyKey, "Payment:Masterpass:ApiKey");
        private string? Secret => ReadSetting(SecretKey, "Payment:Masterpass:Secret");
        private string? BaseUrl => ReadSetting(BaseUrlKey, "Payment:Masterpass:BaseUrl");

        public async Task<PaymentProviderResult> ChargeAsync(
            PaymentChargeRequest request,
            CancellationToken cancellationToken = default)
        {
            if (ShouldSimulate)
                return Simulate("tahsilat", request.OrderReference, request.Amount, request.Currency);

            if (!HasCredentials)
                return PaymentProviderResult.NotConfigured();

            var payload = new
            {
                merchantId = MerchantId,
                apiKey = ApiKey,
                amount = request.Amount,
                currency = request.Currency,
                orderReference = request.OrderReference,
                businessId = request.BusinessId,
                subscriptionId = request.SubscriptionId,
                description = request.Description
            };

            return await SendAsync(
                HttpMethod.Post,
                $"{BaseUrl!.TrimEnd('/')}/v1/payments",
                payload,
                cancellationToken);
        }

        public async Task<PaymentProviderResult> RefundAsync(
            PaymentRefundRequest request,
            CancellationToken cancellationToken = default)
        {
            if (ShouldSimulate)
                return Simulate("iade", request.OrderReference, request.Amount, request.Currency);

            if (!HasCredentials)
                return PaymentProviderResult.NotConfigured();

            var payload = new
            {
                merchantId = MerchantId,
                apiKey = ApiKey,
                transactionId = request.ProviderTransactionId,
                amount = request.Amount,
                currency = request.Currency,
                orderReference = request.OrderReference
            };

            return await SendAsync(
                HttpMethod.Post,
                $"{BaseUrl!.TrimEnd('/')}/v1/payments/refund",
                payload,
                cancellationToken);
        }

        private async Task<PaymentProviderResult> SendAsync(
            HttpMethod method,
            string url,
            object payload,
            CancellationToken cancellationToken)
        {
            try
            {
                using var message = new HttpRequestMessage(method, url);
                message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                message.Headers.Add("X-Api-Key", ApiKey);
                message.Headers.Add("X-Api-Secret", Secret);
                message.Content = new StringContent(
                    JsonSerializer.Serialize(payload),
                    Encoding.UTF8,
                    "application/json");

                using var response = await HttpClient.SendAsync(message, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                ProviderResponse? parsed = null;

                if (!string.IsNullOrWhiteSpace(body))
                {
                    try
                    {
                        parsed = JsonSerializer.Deserialize<ProviderResponse>(
                            body,
                            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    }
                    catch (JsonException)
                    {
                        // Sağlayıcı JSON dışı yanıt döndürdüyse aşağıda durum koduna göre karar verilir.
                    }
                }

                if (response.IsSuccessStatusCode && (parsed?.Success ?? true))
                {
                    return PaymentProviderResult.Success(
                        parsed?.TransactionId,
                        parsed?.Reference);
                }

                return PaymentProviderResult.Failure(
                    parsed?.ErrorCode ?? PaymentProviderErrors.Declined,
                    parsed?.ErrorMessage ?? $"Ödeme sağlayıcısı {(int)response.StatusCode} döndü.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return PaymentProviderResult.Failure(
                    PaymentProviderErrors.Transport,
                    "Ödeme sağlayıcısı zaman aşımına uğradı.");
            }
            catch (HttpRequestException ex)
            {
                return PaymentProviderResult.Failure(
                    PaymentProviderErrors.Transport,
                    $"Ödeme sağlayıcısına ulaşılamadı: {ex.Message}");
            }
        }

        private string? ReadSetting(string environmentKey, string configurationKey)
        {
            var environmentValue = _configuration[environmentKey];
            return string.IsNullOrWhiteSpace(environmentValue)
                ? _configuration[configurationKey]
                : environmentValue;
        }

        /// <summary>
        /// Merchant bilgileri gelene kadar geliştirme/test ortamında işlemi
        /// başarılı sayar. Dönen işlem kimliği <c>SIM-</c> ile başlar; böylece
        /// simüle edilmiş kayıtlar gerçek tahsilatlardan ayırt edilebilir.
        /// </summary>
        private PaymentProviderResult Simulate(
            string operation,
            string orderReference,
            decimal amount,
            string currency)
        {
            var transactionId = $"SIM-{Guid.NewGuid():N}";

            _logger.LogWarning(
                "Masterpass yapılandırılmadı; '{Environment}' ortamında {Operation} simüle edilerek başarılı sayıldı. " +
                "Tutar: {Amount} {Currency}, Referans: {OrderReference}, İşlem: {TransactionId}",
                _environment.EnvironmentName,
                operation,
                amount,
                currency,
                orderReference,
                transactionId);

            return PaymentProviderResult.Success(transactionId, "SIMULATION");
        }

        private sealed class ProviderResponse
        {
            public bool Success { get; set; }
            public string? TransactionId { get; set; }
            public string? Reference { get; set; }
            public string? ErrorCode { get; set; }
            public string? ErrorMessage { get; set; }
        }
    }
}
