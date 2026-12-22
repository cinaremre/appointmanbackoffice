using System.Globalization;
using System.Text;

namespace Rezervise.Domain.Common
{
    /// <summary>
    /// İşletme web adresi (slug) üretim ve normalizasyon kuralları.
    /// Türkçe karakterler ASCII karşılığına çevrilir, küçük harfe dönüştürülür,
    /// boşluk ve uygun olmayan karakterler tireye dönüştürülür/temizlenir.
    /// Üretim yalnızca işletme oluşturulurken yapılır; isim değişikliği slug'ı
    /// etkilemez.
    /// </summary>
    public static class BusinessSlug
    {
        /// <summary>Slug alanının veritabanındaki maksimum uzunluğu.</summary>
        public const int MaxLength = 80;

        /// <summary>Normalizasyon sonrası boş slug için kullanılan yedek değer.</summary>
        public const string Fallback = "isletme";

        /// <summary>Web uygulamasının kök seviyesinde kullandığı ayrılmış rotalar.</summary>
        private static readonly HashSet<string> ReservedRoutes = new(StringComparer.OrdinalIgnoreCase)
        {
            "api",
            "admin",
            "login",
            "register",
            "profile",
            "dashboard",
            "settings",
            "support"
        };

        /// <summary>
        /// Verilen metni slug biçimine normalize eder.
        /// Her durumda boş olmayan ve yalnızca küçük harf/rakam/tire içeren
        /// en fazla <see cref="MaxLength"/> karakterlik bir değer döner.
        /// </summary>
        public static string Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return Fallback;

            // Türkçe karakterleri büyük/küçük harf farkına duyarlılık olmadan
            // önce ASCII karşılıklarına dönüştür.
            var replaced = value
                .Replace('ç', 'c').Replace('Ç', 'c')
                .Replace('ğ', 'g').Replace('Ğ', 'g')
                .Replace('ı', 'i').Replace('İ', 'i').Replace('I', 'i')
                .Replace('ö', 'o').Replace('Ö', 'o')
                .Replace('ş', 's').Replace('Ş', 's')
                .Replace('ü', 'u').Replace('Ü', 'u');

            // Kalan aksanlı Latin harfleri (ör. â, î, u) taban harflerine indir.
            var decomposed = replaced.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            var pendingHyphen = false;

            foreach (var ch in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                    continue;

                var lower = char.ToLowerInvariant(ch);

                if (lower is >= 'a' and <= 'z' || lower is >= '0' and <= '9')
                {
                    if (pendingHyphen && sb.Length > 0)
                        sb.Append('-');

                    pendingHyphen = false;
                    sb.Append(lower);
                }
                else
                {
                    // Boşluk, tire ve uygun olmayan tüm karakterler ayırıcı
                    // kabul edilir; tekrarlanan ayırıcılar tek tireye iner.
                    pendingHyphen = sb.Length > 0;
                }
            }

            var slug = sb.ToString().Trim('-');

            if (slug.Length > MaxLength)
                slug = slug[..MaxLength].TrimEnd('-');

            return string.IsNullOrEmpty(slug) ? Fallback : slug;
        }

        /// <summary>Slug ayrılmış bir web rotasıyla çakışıyor mu?</summary>
        public static bool IsReserved(string? slug)
            => !string.IsNullOrWhiteSpace(slug) && ReservedRoutes.Contains(slug.Trim());

        /// <summary>
        /// Verilen slug'ı kullanan kayıtlar dikkate alınarak çakışmasız yeni
        /// bir slug üretir. Çakışma durumunda <c>-2</c>, <c>-3</c> ... soneki
        /// eklenir; ayrılmış rotalar da kullanılmaz.
        /// </summary>
        public static string GenerateUnique(string? name, IEnumerable<string>? takenSlugs)
        {
            var baseSlug = Normalize(name);
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (takenSlugs is not null)
            {
                foreach (var slug in takenSlugs)
                {
                    if (!string.IsNullOrWhiteSpace(slug))
                        taken.Add(slug.Trim());
                }
            }

            var suffix = IsReserved(baseSlug) ? 2 : 1;

            while (true)
            {
                var candidate = AppendSuffix(baseSlug, suffix);

                if (!IsReserved(candidate) && !taken.Contains(candidate))
                    return candidate;

                suffix++;
            }
        }

        /// <summary>
        /// Çakışma sorgusunda kullanılacak ön ek. Üretilen tüm adaylar bu ön
        /// ekle başlar; uzun isimlerde kısaltılmış taban dikkate alınır.
        /// </summary>
        public static string GetCollisionPrefix(string? name)
        {
            var baseSlug = Normalize(name);
            var prefixLength = Math.Min(baseSlug.Length, MaxLength - 12);
            return prefixLength > 0 ? baseSlug[..prefixLength].TrimEnd('-') : Fallback;
        }

        private static string AppendSuffix(string baseSlug, int suffix)
        {
            if (suffix <= 1)
                return baseSlug;

            var suffixText = "-" + suffix.ToString(CultureInfo.InvariantCulture);
            var maxBaseLength = MaxLength - suffixText.Length;
            var trimmedBase = maxBaseLength > 0
                ? baseSlug[..Math.Min(baseSlug.Length, maxBaseLength)].TrimEnd('-')
                : string.Empty;

            if (string.IsNullOrEmpty(trimmedBase))
                trimmedBase = Fallback;

            return trimmedBase + suffixText;
        }
    }
}
