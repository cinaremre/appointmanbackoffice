using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Rezervise.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Rezervise.Infrastructure.Services
{
    /// <summary>
    /// Masterpass ödeme sağlayıcısı. Merchant bilgileri (MERCHANT_ID,
    /// API_KEY, SECRET, BASE_URL) tanımlanana kadar <see cref="IsConfigured"/>
    /// false döner ve tüm çağrılar <c>PROVIDER_NOT_CONFIGURED</c> ile
    /// sonuçlanır; hiçbir akış istisna atıp sistemi düşürmez.
    /// </summary>
    public class MasterpassPaymentProvider : IPaymentProvider
    {
        /// <summary>Kayıtlarda kullanılan sağlayıcı adı.</summary>
        public const string ProviderName = "Masterpass";

        private const string MerchantIdKey = "MERCHANT_ID";
        private const string ApiKeyKey = "API_KEY";
        private const string SecretKey = "SECRET";
        private const string BaseUrlKey = "BASE_URL";

        private static readonly HttpClient HttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        private readonly IConfiguration _configuration;

        public MasterpassPaymentProvider(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public string Name => ProviderName;

        public bool IsConfigured
            => !string.IsNullOrWhiteSpace(MerchantId)
               && !string.IsNullOrWhiteSpace(ApiKey)
               && !string.IsNullOrWhiteSpace(Secret)
               && !string.IsNullOrWhiteSpace(BaseUrl);

        private string? MerchantId => ReadSetting(MerchantIdKey, "Payment:Masterpass:MerchantId");
        private string? ApiKey => ReadSetting(ApiKeyKey, "Payment:Masterpass:ApiKey");
        private string? Secret => ReadSetting(SecretKey, "Payment:Masterpass:Secret");
        private string? BaseUrl => ReadSetting(BaseUrlKey, "Payment:Masterpass:BaseUrl");

        public async Task<PaymentProviderResult> ChargeAsync(
            PaymentChargeRequest request,
            CancellationToken cancellationToken = default)
        {
            if (!IsConfigured)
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
            if (!IsConfigured)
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
