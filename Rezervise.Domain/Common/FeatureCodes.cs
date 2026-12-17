namespace Rezervise.Domain.Common
{
    /// <summary>
    /// Sistemde tanımlanabilir tüm özelliklerin kodları.
    /// Kodlar FeatureDefinition.Code alanında benzersiz olarak saklanır;
    /// uygulama kodu magic string yerine bu sabitleri kullanır.
    /// </summary>
    public static class FeatureCodes
    {
        // ===== Core (zorunlu, ücretsiz, kapatılamaz) =====
        public const string AppointmentBasic = "APPOINTMENT_BASIC";
        public const string CalendarBasic = "CALENDAR_BASIC";
        public const string StaffServiceBasic = "STAFF_SERVICE_BASIC";
        public const string GuestCustomerBasic = "GUEST_CUSTOMER_BASIC";
        public const string NotificationBasic = "NOTIFICATION_BASIC";
        public const string ConfirmationBasic = "CONFIRMATION_BASIC";
        public const string DashboardBasic = "DASHBOARD_BASIC";
        public const string BlacklistBasic = "BLACKLIST_BASIC";
        public const string ReviewBasic = "REVIEW_BASIC";
        public const string NoShowRiskBasic = "NO_SHOW_RISK_BASIC";

        // ===== Premium (Add-on) =====
        public const string WhatsAppReminder = "WHATSAPP_REMINDER";
        public const string SmsReminder = "SMS_REMINDER";
        public const string WaitlistAutomation = "WAITLIST_AUTOMATION";
        public const string ReengagementAutomation = "REENGAGEMENT_AUTOMATION";
        public const string AdvancedReporting = "ADVANCED_REPORTING";
        public const string DynamicPricing = "DYNAMIC_PRICING";
        public const string RecurringAppointments = "RECURRING_APPOINTMENTS";
        public const string ResourceCapacity = "RESOURCE_CAPACITY";
        public const string GroupBookings = "GROUP_BOOKINGS";
        public const string WalkInQueue = "WALKIN_QUEUE";
        public const string ReviewReply = "REVIEW_REPLY";
        public const string StockManagement = "STOCK_MANAGEMENT";
        public const string CashManagement = "CASH_MANAGEMENT";
        public const string CommissionManagement = "COMMISSION_MANAGEMENT";
        public const string ServicePackages = "SERVICE_PACKAGES";
        public const string MarketingAttribution = "MARKETING_ATTRIBUTION";
        public const string DataImport = "DATA_IMPORT";

        /// <summary>
        /// Abonelik kaydı olmayan işletmelerde varsayılan olarak AÇIK
        /// olan zorunlu temel özellikler.
        /// </summary>
        public static readonly string[] BasicDefaults =
        {
            AppointmentBasic,
            CalendarBasic,
            StaffServiceBasic,
            GuestCustomerBasic,
            NotificationBasic,
            ConfirmationBasic,
            DashboardBasic,
            BlacklistBasic,
            ReviewBasic,
            NoShowRiskBasic
        };

        /// <summary>
        /// Prompt öncesinde var olan premium modüller; mevcut işletmeler için
        /// 12 ay geriye dönük uyum (grandfathering) kapsamındadır.
        /// </summary>
        public static readonly string[] LegacyPremiumCodes =
        {
            WhatsAppReminder,
            SmsReminder,
            WaitlistAutomation,
            ReengagementAutomation,
            AdvancedReporting,
            StockManagement,
            CashManagement,
            CommissionManagement,
            ServicePackages,
            MarketingAttribution,
            DataImport
        };
    }
}
