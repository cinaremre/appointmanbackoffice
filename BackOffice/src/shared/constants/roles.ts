/**
 * Kullanıcı rolü etiketleri.
 *
 * Backend `EnumUserRole` değerleri İngilizce serileşir; arayüzde kullanıcıya
 * Türkçe karşılıkları gösterilir. Bilinmeyen roller ham metinle döner.
 */
export const ROLE_LABELS: Record<string, string> = {
  Customer: "Müşteri",
  BusinessOwner: "İşletme Sahibi",
  Admin: "Yönetici",
  SuperAdmin: "Süper Yönetici",
  Employee: "Çalışan",
  Moderator: "Moderatör",
  Support: "Destek",
  PlatformAdmin: "Platform Yöneticisi",
  FinanceAdmin: "Finans Yöneticisi",
  SupportAgent: "Destek Temsilcisi",
  MarketingAdmin: "Pazarlama Yöneticisi",
  ContentManager: "İçerik Yöneticisi",
  Auditor: "Denetçi",
  ReadOnlyAnalyst: "Salt Okunur Analist",
};

/** Rol adını Türkçe etikete çevirir; boşta "-", bilinmeyende ham değer. */
export function roleLabel(raw: string | null | undefined): string {
  if (!raw) return "-";
  return ROLE_LABELS[raw] ?? raw;
}
