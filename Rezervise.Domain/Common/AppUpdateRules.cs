using System.Globalization;

namespace Rezervise.Domain.Common
{
    /// <summary>
    /// Mobil uygulama sürüm karşılaştırma ve platform doğrulama kuralları.
    /// Sürümler her zaman üç parçalı ("2.0.0") ve sayısal olmalıdır.
    /// </summary>
    public static class AppUpdateRules
    {
        public const string Ios = "ios";
        public const string Android = "android";

        public static readonly IReadOnlyList<string> Platforms = new[] { Ios, Android };

        /// <summary>Platform değerini küçük harfe normalize eder; ios/android değilse false döner.</summary>
        public static bool TryNormalizePlatform(string? value, out string platform)
        {
            platform = string.Empty;

            if (string.IsNullOrWhiteSpace(value))
                return false;

            var normalized = value.Trim().ToLowerInvariant();
            if (normalized is not (Ios or Android))
                return false;

            platform = normalized;
            return true;
        }

        /// <summary>Üç parçalı sayısal sürüm ("x.y.z") biçimini doğrular.</summary>
        public static bool IsValidVersion(string? version)
            => TryParseVersion(version, out _);

        /// <summary>İki sürümü parça parça karşılaştırır; a &lt; b ise negatif döner.</summary>
        public static int CompareVersions(string a, string b)
        {
            if (!TryParseVersion(a, out var left))
                throw new ArgumentException("Geçersiz sürüm biçimi.", nameof(a));

            if (!TryParseVersion(b, out var right))
                throw new ArgumentException("Geçersiz sürüm biçimi.", nameof(b));

            var major = left.Major.CompareTo(right.Major);
            if (major != 0)
                return major;

            var minor = left.Minor.CompareTo(right.Minor);
            if (minor != 0)
                return minor;

            return left.Patch.CompareTo(right.Patch);
        }

        private static bool TryParseVersion(string? version, out (int Major, int Minor, int Patch) parsed)
        {
            parsed = default;

            if (string.IsNullOrWhiteSpace(version))
                return false;

            var parts = version.Trim().Split('.');
            if (parts.Length != 3)
                return false;

            if (!TryParsePart(parts[0], out var major)
                || !TryParsePart(parts[1], out var minor)
                || !TryParsePart(parts[2], out var patch))
            {
                return false;
            }

            parsed = (major, minor, patch);
            return true;
        }

        private static bool TryParsePart(string value, out int number)
        {
            number = 0;

            if (value.Length == 0)
                return false;

            foreach (var ch in value)
            {
                if (ch < '0' || ch > '9')
                    return false;
            }

            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }
    }
}
