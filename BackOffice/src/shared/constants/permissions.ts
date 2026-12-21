/**
 * Rol -> permission eşlemesinin frontend kopyası (doküman 5.2/5.3).
 * Bu KULLANICI DENeyimi içindir: menüler ve aksiyon butonları gizlenir.
 * Nihai yetki kontrolü backend policy'lerinde yapılır.
 */

export const PERMISSIONS = {
  businessRead: "business.read",
  businessUpdate: "business.update",
  businessSuspend: "business.suspend",
  businessApprove: "business.approve",
  categoryRead: "category.read",
  categoryCreate: "category.create",
  categoryUpdate: "category.update",
  categoryArchive: "category.archive",
  serviceRead: "service.read",
  serviceUpdate: "service.update",
  serviceBulkUpdate: "service.bulk_update",
  appointmentRead: "appointment.read",
  appointmentCancel: "appointment.cancel",
  userRead: "admin.user.read",
  userManage: "admin.user.manage",
  subscriptionRead: "subscription.read",
  subscriptionUpdate: "subscription.update",
  featureManage: "feature.manage",
  featureRead: "feature.read",
  featureOverride: "feature.override",
  financeRead: "finance.read",
  notificationRead: "notification.read",
  notificationRetry: "notification.retry",
  marketingRead: "marketing.read",
  stockRead: "stock.read",
  packageRead: "package.read",
  reportRead: "report.read",
  auditRead: "audit.read",
  operationsRead: "operations.read",
  appUpdateRead: "app_update.read",
  appUpdateManage: "app_update.manage",
} as const;

export type Permission = (typeof PERMISSIONS)[keyof typeof PERMISSIONS];

/**
 * İşletme sahibi izinleri: owner portal uçları. Scope her zaman
 * JWT kimliğinden türetilen işletme kapsamıdır; nihai kontrol sunucudadır.
 */
export const OWNER_PERMISSIONS = {
  dashboard: "owner.dashboard",
  business: "owner.business",
  employees: "owner.employees",
  services: "owner.services",
  appointments: "owner.appointments",
  finance: "owner.finance",
  stock: "owner.stock",
  packages: "owner.packages",
  reviews: "owner.reviews",
  // Yetkilendirme modülü: izin/özel saat onay kuyruğu ve takvim görünümü.
  approvals: "owner.approvals",
  specialWorkingHours: "owner.special_working_hours",
} as const;

export type OwnerPermission = (typeof OWNER_PERMISSIONS)[keyof typeof OWNER_PERMISSIONS];

const PLATFORM_ADMIN: Permission[] = [
  PERMISSIONS.businessRead, PERMISSIONS.businessUpdate, PERMISSIONS.businessSuspend,
  PERMISSIONS.businessApprove,
  PERMISSIONS.categoryRead, PERMISSIONS.categoryCreate, PERMISSIONS.categoryUpdate, PERMISSIONS.categoryArchive,
  PERMISSIONS.serviceRead, PERMISSIONS.serviceUpdate, PERMISSIONS.serviceBulkUpdate,
  PERMISSIONS.appointmentRead, PERMISSIONS.appointmentCancel,
  PERMISSIONS.userRead, PERMISSIONS.userManage,
  PERMISSIONS.subscriptionRead, PERMISSIONS.subscriptionUpdate, PERMISSIONS.featureOverride, PERMISSIONS.featureManage, PERMISSIONS.featureRead, PERMISSIONS.financeRead,
  PERMISSIONS.stockRead, PERMISSIONS.packageRead, PERMISSIONS.notificationRead,
  PERMISSIONS.marketingRead, PERMISSIONS.reportRead, PERMISSIONS.auditRead,
  PERMISSIONS.operationsRead,
  PERMISSIONS.appUpdateRead,
  PERMISSIONS.appUpdateManage,
];

export const ROLE_PERMISSIONS: Record<string, (Permission | OwnerPermission)[]> = {
  SuperAdmin: Object.values(PERMISSIONS),
  PlatformAdmin: PLATFORM_ADMIN,
  FinanceAdmin: [
    PERMISSIONS.subscriptionRead, PERMISSIONS.featureRead,
    PERMISSIONS.financeRead, PERMISSIONS.reportRead, PERMISSIONS.businessRead,
    PERMISSIONS.auditRead, PERMISSIONS.operationsRead,
  ],
  SupportAgent: [
    PERMISSIONS.businessRead, PERMISSIONS.appointmentRead, PERMISSIONS.appointmentCancel,
    PERMISSIONS.userRead, PERMISSIONS.notificationRead, PERMISSIONS.operationsRead,
  ],
  MarketingAdmin: [
    PERMISSIONS.marketingRead, PERMISSIONS.reportRead, PERMISSIONS.businessRead, PERMISSIONS.auditRead,
  ],
  ContentManager: [
    PERMISSIONS.categoryRead, PERMISSIONS.categoryCreate, PERMISSIONS.categoryUpdate, PERMISSIONS.categoryArchive,
    PERMISSIONS.serviceRead, PERMISSIONS.serviceUpdate, PERMISSIONS.serviceBulkUpdate,
  ],
  Auditor: [
    PERMISSIONS.auditRead, PERMISSIONS.businessRead, PERMISSIONS.appointmentRead, PERMISSIONS.userRead,
    PERMISSIONS.financeRead, PERMISSIONS.operationsRead, PERMISSIONS.reportRead, PERMISSIONS.subscriptionRead,
    PERMISSIONS.notificationRead, PERMISSIONS.marketingRead, PERMISSIONS.stockRead, PERMISSIONS.packageRead,
  ],
  ReadOnlyAnalyst: [
    PERMISSIONS.reportRead, PERMISSIONS.businessRead, PERMISSIONS.appointmentRead, PERMISSIONS.subscriptionRead,
  ],
  Admin: [
    PERMISSIONS.businessRead, PERMISSIONS.businessUpdate, PERMISSIONS.businessSuspend,
    PERMISSIONS.businessApprove,
    PERMISSIONS.categoryRead, PERMISSIONS.categoryUpdate, PERMISSIONS.serviceRead, PERMISSIONS.serviceUpdate,
    PERMISSIONS.appointmentRead, PERMISSIONS.appointmentCancel, PERMISSIONS.userRead, PERMISSIONS.userManage,
    PERMISSIONS.subscriptionRead, PERMISSIONS.featureRead, PERMISSIONS.featureOverride, PERMISSIONS.featureManage, PERMISSIONS.financeRead,
    PERMISSIONS.notificationRead, PERMISSIONS.marketingRead, PERMISSIONS.reportRead, PERMISSIONS.auditRead,
    PERMISSIONS.operationsRead,
    PERMISSIONS.appUpdateRead, PERMISSIONS.appUpdateManage,
  ],
  // İşletme sahibi: yalnızca owner portal uçları (kendi işletmesi).
  BusinessOwner: Object.values(OWNER_PERMISSIONS),
};

/** Rol listesinden permission'a sahip mı? SuperAdmin her izne sahiptir. */
export function hasPermission(
  roles: string[],
  permission: Permission | OwnerPermission,
): boolean {
  if (roles.includes("SuperAdmin")) return true;
  return roles.some(
    (role) => ROLE_PERMISSIONS[role]?.includes(permission as Permission),
  );
}
