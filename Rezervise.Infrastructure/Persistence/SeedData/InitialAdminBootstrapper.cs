using System.Text.Json;
using Rezervise.Application.Common.Security;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.ValueObjects;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// Üretim ortamındaki ilk yöneticiyi demo seed'den bağımsız, açıkça
    /// yapılandırılmış ve denetim kaydı üreten bir adımla oluşturur.
    /// </summary>
    /// <remarks>
    /// Demo kullanıcılar sabit parola özetiyle oluşturulur; bu sınıf ise parolayı
    /// yalnızca dağıtım ortamının secret deposundan okur, BCrypt ile hash'ler ve
    /// değeri hiçbir zaman loglamaz. Yapılandırma boşsa hiçbir şey yapmaz.
    /// Zaten bir yönetici varsa tekrar çalışmaz (idempotent).
    /// </remarks>
    public static class InitialAdminBootstrapper
    {
        /// <summary>Yapılandırma bölümü adı.</summary>
        public const string SectionName = "InitialAdmin";

        /// <summary>
        /// Yapılandırma varsa ve ortam üretim/hazırlık ise ilk yöneticiyi oluşturur.
        /// </summary>
        /// <param name="context">Uygulama veritabanı bağlamı.</param>
        /// <param name="configuration">Uygulama yapılandırması.</param>
        /// <param name="logger">Logger.</param>
        /// <param name="environmentName">ASP.NET Core ortam adı.</param>
        /// <param name="cancellationToken">İptal token'ı.</param>
        public static async Task EnsureCreatedAsync(
            AppDbContext context,
            IConfiguration configuration,
            ILogger logger,
            string? environmentName,
            CancellationToken cancellationToken = default)
        {
            if (!SeedEnvironmentPolicy.AllowsInitialAdminBootstrap(environmentName))
                return;

            var section = configuration.GetSection(SectionName);
            var email = section["Email"]?.Trim();
            var password = section["Password"];
            var phone = section["PhoneNumber"]?.Trim();
            var firstName = section["FirstName"]?.Trim();
            var lastName = section["LastName"]?.Trim();

            // Bölüm tamamen boşsa kurulum adımı istenmemiştir.
            if (string.IsNullOrWhiteSpace(email)
                && string.IsNullOrWhiteSpace(password)
                && string.IsNullOrWhiteSpace(phone))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(email)
                || string.IsNullOrWhiteSpace(password)
                || string.IsNullOrWhiteSpace(phone))
            {
                throw new InvalidOperationException(
                    "InitialAdmin yapılandırması eksik. Email, PhoneNumber ve Password birlikte verilmelidir.");
            }

            if (!PasswordPolicy.IsStrong(password))
            {
                throw new InvalidOperationException(
                    "InitialAdmin.Password parola politikasını karşılamıyor (8-128 karakter; büyük/küçük harf, rakam ve sembol).");
            }

            // Zaten bir yönetici varsa hiçbir şey yapılmaz: kurulum adımı idempotenttir.
            var adminExists = await context.Users.AnyAsync(
                user => user.Role == EnumUserRole.SuperAdmin
                        || user.Role == EnumUserRole.Admin
                        || user.Role == EnumUserRole.PlatformAdmin,
                cancellationToken);

            if (adminExists)
            {
                logger.LogInformation(
                    "İlk yönetici kurulumu atlandı: veritabanında zaten bir yönetici hesabı var.");
                return;
            }

            if (await context.Users.AnyAsync(user => user.Email == email, cancellationToken))
            {
                throw new InvalidOperationException(
                    "InitialAdmin.Email ile eşleşen bir kullanıcı zaten var; ilk yönetici oluşturulmadı.");
            }

            PhoneNumber phoneNumber;

            try
            {
                phoneNumber = new PhoneNumber(phone);
            }
            catch (DomainException)
            {
                throw new InvalidOperationException(
                    "InitialAdmin.PhoneNumber geçerli bir telefon numarası değil.");
            }

            var user = new User(
                Guid.NewGuid(),
                string.IsNullOrWhiteSpace(firstName) ? "Sistem" : firstName,
                string.IsNullOrWhiteSpace(lastName) ? "Yönetici" : lastName,
                new Email(email),
                phoneNumber,
                EnumUserRole.SuperAdmin);

            user.SetPasswordHash(BCrypt.Net.BCrypt.HashPassword(password));

            // Kurulum adımını yürüten kişi bu hesabı kullanacaksa iletişim
            // doğrulaması dağıtım sırasında tamamlanmış sayılır; aksi halde
            // hiçbir kullanıcı giriş yapamaz.
            user.VerifyEmail();
            user.VerifyPhone();
            user.ClearDomainEvents();

            context.Users.Add(user);

            // Denetlenebilirlik: kim, ne zaman, hangi yöntemle oluşturuldu.
            context.AdminAuditLogs.Add(new AdminAuditLog(
                user.Id,
                "Bootstrap",
                null,
                "User",
                user.Id.ToString(),
                "InitialAdminProvisioned",
                DateTime.UtcNow,
                newValues: JsonSerializer.Serialize(new { role = user.Role.ToString(), email }),
                reason: "Üretim ortamı ilk yönetici kurulumu (InitialAdmin yapılandırması).",
                correlationId: "startup-initial-admin"));

            await context.SaveChangesAsync(cancellationToken);

            logger.LogWarning(
                "İlk üretim yöneticisi oluşturuldu: {Email}. Parola yalnızca yapılandırmadan okundu ve loglanmadı. " +
                "Kurulum tamamlandıktan sonra InitialAdmin.Password dağıtım yapılandırmasından kaldırılmalıdır.",
                email);
        }
    }
}
