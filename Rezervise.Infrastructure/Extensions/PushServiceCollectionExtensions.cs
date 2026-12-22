using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Services;
using Rezervise.Infrastructure.Services.Push;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Extensions
{
    /// <summary>
    /// Push bildirim hattının kayıt yardımcıları. Kuyruk veritabanındadır
    /// (<see cref="PushOutboxQueue"/>); gönderimi <see cref="PushDispatcher"/>
    /// yapar ve Mobil host'taki arka plan servisi tarafından çalıştırılır.
    /// </summary>
    public static class PushServiceCollectionExtensions
    {
        /// <summary>
        /// FCM ayarlarını, kalıcı kuyruğu ve seçilen taşımayı kaydeder.
        /// FCM yapılandırması veya service account dosyası eksikse log taşıması
        /// kullanılır; uygulama asla başlangıçta patlamaz.
        /// </summary>
        public static IServiceCollection AddPushInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuration);

            var settings = PushSettings.FromConfiguration(configuration);
            services.AddSingleton(settings);

            services.AddScoped<IPushQueue, PushOutboxQueue>();
            services.AddScoped<IPushDispatcher, PushDispatcher>();

            if (settings.HasFcmConfiguration && File.Exists(settings.ServiceAccountPath))
            {
                services.AddSingleton<IPushNotificationSender, FcmPushNotificationSender>();
            }
            else
            {
                services.AddSingleton<IPushNotificationSender>(sp =>
                {
                    var logger = sp.GetRequiredService<ILogger<LogPushNotificationSender>>();

                    if (settings.HasFcmConfiguration)
                    {
                        logger.LogError(
                            "FCM service account dosyası bulunamadı: {Path}. Push log modunda çalışıyor.",
                            settings.ServiceAccountPath);
                    }

                    return new LogPushNotificationSender(logger);
                });
            }

            return services;
        }
    }
}
