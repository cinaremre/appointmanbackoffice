namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// Demo/örnek verinin hangi ortamlarda yüklenebileceğini tek kaynaktan belirler.
    /// </summary>
    /// <remarks>
    /// Bu sınıf güvenlik sınırıdır: üretim veya hazırlık ortamlarında örnek
    /// kullanıcılar ve sabit parola özetleri asla oluşturulmamalıdır. Yeni bir
    /// ortam adı eklenirse varsayılan davranış "seed etme" olmalıdır.
    /// </remarks>
    public static class SeedEnvironmentPolicy
    {
        /// <summary>Test ortamının ASP.NET Core ortam adı.</summary>
        public const string TestEnvironmentName = "Test";

        /// <summary>
        /// Yalnızca açıkça geliştirme veya test olan ortamlarda seed çalıştırılır.
        /// Production, Staging ve bilinmeyen tüm adlar güvenli tarafta kalır.
        /// </summary>
        /// <param name="environmentName">ASP.NET Core ortam adı.</param>
        /// <returns>Demo veri yüklenebilir mi.</returns>
        public static bool ShouldSeed(string? environmentName)
            => string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase)
               || string.Equals(environmentName, TestEnvironmentName, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// İlk üretim yöneticisi için ayrı ve denetlenebilir kurulum adımının
        /// çalışabileceği ortamlar. Geliştirme/testte demo seed zaten kullanıcı
        /// oluşturduğu için bu adım buralarda çalışmaz.
        /// </summary>
        /// <param name="environmentName">ASP.NET Core ortam adı.</param>
        /// <returns>İlk yönetici kurulumu denenebilir mi.</returns>
        public static bool AllowsInitialAdminBootstrap(string? environmentName)
            => !ShouldSeed(environmentName);
    }
}
