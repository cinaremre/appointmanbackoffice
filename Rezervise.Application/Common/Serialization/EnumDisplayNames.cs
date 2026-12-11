using System.Globalization;
using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.Serialization;

/// <summary>
/// Enum değerlerinin Türkçe görünen adlarını tutar. API yanıtlarında sayısal
/// enum alanları korunur; bu sınıf aynı alanın yanına eklenen <c>...Name</c>
/// alanının metnini üretir.
/// </summary>
public static class EnumDisplayNames
{
    private static readonly IReadOnlyDictionary<Type, IReadOnlyDictionary<int, string>> Maps = BuildMaps();

    /// <summary>Enum değerinin Türkçe adını döndürür; eşleme yoksa enum adına düşer.</summary>
    public static string Get<TEnum>(TEnum value) where TEnum : struct, Enum
        => Get(typeof(TEnum), value) ?? value.ToString();

    /// <summary>
    /// Nullable enum dahil verilen değerin Türkçe adını döndürür.
    /// Null değer için null döner.
    /// </summary>
    public static string? Get(Type enumType, object? value)
    {
        if (value is null)
            return null;

        var type = Nullable.GetUnderlyingType(enumType) ?? enumType;
        if (!type.IsEnum)
            return Convert.ToString(value, CultureInfo.InvariantCulture);

        var key = Convert.ToInt32(value, CultureInfo.InvariantCulture);
        if (Maps.TryGetValue(type, out var map) && map.TryGetValue(key, out var text))
            return text;

        return value.ToString();
    }

    private static IReadOnlyDictionary<Type, IReadOnlyDictionary<int, string>> BuildMaps()
    {
        return new Dictionary<Type, IReadOnlyDictionary<int, string>>
        {
            [typeof(EnumAccountStatus)] = Map(
                (EnumAccountStatus.Active, "Aktif"),
                (EnumAccountStatus.Inactive, "Pasif"),
                (EnumAccountStatus.Locked, "Kilitli"),
                (EnumAccountStatus.PendingVerification, "Doğrulama Bekliyor"),
                (EnumAccountStatus.Deleted, "Silindi")),

            [typeof(EnumAppointmentStatus)] = Map(
                (EnumAppointmentStatus.Pending, "Beklemede"),
                (EnumAppointmentStatus.Confirmed, "Onaylandı"),
                (EnumAppointmentStatus.Completed, "Tamamlandı"),
                (EnumAppointmentStatus.Cancelled, "İptal Edildi"),
                (EnumAppointmentStatus.NoShow, "Gelmedi"),
                (EnumAppointmentStatus.Rescheduled, "Yeniden Planlandı")),

            [typeof(EnumApprovalStatus)] = Map(
                (EnumApprovalStatus.Pending, "Onay Bekliyor"),
                (EnumApprovalStatus.Approved, "Onaylandı"),
                (EnumApprovalStatus.Rejected, "Reddedildi")),

            [typeof(EnumAttributionModel)] = Map(
                (EnumAttributionModel.LastNonDirectClick, "Son Doğrudan Olmayan Tıklama"),
                (EnumAttributionModel.FirstKnownTouch, "Bilinen İlk Temas"),
                (EnumAttributionModel.Direct, "Doğrudan"),
                (EnumAttributionModel.Organic, "Organik"),
                (EnumAttributionModel.Paid, "Ücretli"),
                (EnumAttributionModel.Unknown, "Bilinmiyor")),

            [typeof(EnumBillingPeriod)] = Map(
                (EnumBillingPeriod.Monthly, "Aylık"),
                (EnumBillingPeriod.Yearly, "Yıllık")),

            [typeof(EnumBulkOperationStatus)] = Map(
                (EnumBulkOperationStatus.Pending, "Beklemede"),
                (EnumBulkOperationStatus.Validating, "Doğrulanıyor"),
                (EnumBulkOperationStatus.AwaitingApproval, "Onay Bekliyor"),
                (EnumBulkOperationStatus.Running, "Çalışıyor"),
                (EnumBulkOperationStatus.PartiallyCompleted, "Kısmen Tamamlandı"),
                (EnumBulkOperationStatus.Completed, "Tamamlandı"),
                (EnumBulkOperationStatus.Failed, "Başarısız"),
                (EnumBulkOperationStatus.Cancelled, "İptal Edildi")),

            [typeof(EnumBulkOperationType)] = Map(
                (EnumBulkOperationType.DeactivateServices, "Hizmetleri Pasife Al"),
                (EnumBulkOperationType.ActivateServices, "Hizmetleri Aktife Al"),
                (EnumBulkOperationType.ChangeServiceCategory, "Hizmet Kategorisini Değiştir")),

            [typeof(EnumBusinessStatus)] = Map(
                (EnumBusinessStatus.Active, "Aktif"),
                (EnumBusinessStatus.Inactive, "Pasif"),
                (EnumBusinessStatus.PendingVerification, "Doğrulama Bekliyor"),
                (EnumBusinessStatus.Suspended, "Askıya Alındı"),
                (EnumBusinessStatus.Closed, "Kapalı")),

            [typeof(EnumBusinessType)] = Map(
                (EnumBusinessType.Barber, "Berber"),
                (EnumBusinessType.Dentist, "Diş Hekimi"),
                (EnumBusinessType.Tattoo, "Dövmeci"),
                (EnumBusinessType.Waxing, "Ağdacı"),
                (EnumBusinessType.Hairdresser, "Kuaför"),
                (EnumBusinessType.NailSalon, "Tırnak Salonu"),
                (EnumBusinessType.Spa, "Spa"),
                (EnumBusinessType.Massage, "Masaj Salonu"),
                (EnumBusinessType.Makeup, "Makyaj Sanatçısı"),
                (EnumBusinessType.Piercing, "Piercing"),
                (EnumBusinessType.Physiotherapy, "Fizyoterapi"),
                (EnumBusinessType.HealthCenter, "Sağlık Merkezi"),
                (EnumBusinessType.Psychologist, "Psikolog"),
                (EnumBusinessType.BeautyCenter, "Güzellik Merkezi"),
                (EnumBusinessType.CosmeticClinic, "Kozmetik Kliniği"),
                (EnumBusinessType.PersonalTrainer, "Kişisel Antrenör"),
                (EnumBusinessType.YogaStudio, "Yoga Stüdyosu"),
                (EnumBusinessType.Nutritionist, "Beslenme Danışmanı"),
                (EnumBusinessType.Acupuncture, "Akupunktur"),
                (EnumBusinessType.Chiropractor, "Kayropraktör"),
                (EnumBusinessType.Optometrist, "Göz Doktoru"),
                (EnumBusinessType.Dermatologist, "Cilt Doktoru"),
                (EnumBusinessType.Other, "Diğer")),

            [typeof(EnumCampaignChannel)] = Map(
                (EnumCampaignChannel.Instagram, "Instagram"),
                (EnumCampaignChannel.MetaAds, "Meta Reklamları"),
                (EnumCampaignChannel.GoogleAds, "Google Reklamları"),
                (EnumCampaignChannel.Organic, "Organik"),
                (EnumCampaignChannel.Direct, "Doğrudan"),
                (EnumCampaignChannel.Other, "Diğer")),

            [typeof(EnumCashMovementType)] = Map(
                (EnumCashMovementType.CashIn, "Nakit Girişi"),
                (EnumCashMovementType.CashOut, "Nakit Çıkışı"),
                (EnumCashMovementType.CashDrop, "Kasa Düşümü"),
                (EnumCashMovementType.CashRecount, "Yeniden Sayım Düzeltmesi")),

            [typeof(EnumCashSessionStatus)] = Map(
                (EnumCashSessionStatus.Open, "Açık"),
                (EnumCashSessionStatus.Closed, "Kapalı")),

            [typeof(EnumCommissionAccrualStatus)] = Map(
                (EnumCommissionAccrualStatus.Accrued, "Tahakkuk Etti"),
                (EnumCommissionAccrualStatus.Paid, "Ödendi"),
                (EnumCommissionAccrualStatus.Reversed, "Ters Çevrildi")),

            [typeof(EnumCommissionCalculationType)] = Map(
                (EnumCommissionCalculationType.ServicePercent, "Hizmet Yüzdesi"),
                (EnumCommissionCalculationType.EmployeePercent, "Çalışan Yüzdesi"),
                (EnumCommissionCalculationType.FixedPerService, "Hizmet Başına Sabit Tutar"),
                (EnumCommissionCalculationType.ProductPercent, "Ürün Yüzdesi"),
                (EnumCommissionCalculationType.TieredPercent, "Kademeli Yüzde")),

            [typeof(EnumCommissionPayoutStatus)] = Map(
                (EnumCommissionPayoutStatus.Pending, "Ödeme Bekliyor"),
                (EnumCommissionPayoutStatus.Paid, "Ödendi")),

            [typeof(EnumConsentAction)] = Map(
                (EnumConsentAction.Granted, "İzin Verildi"),
                (EnumConsentAction.Withdrawn, "İzin Geri Çekildi")),

            [typeof(EnumConsentChannel)] = Map(
                (EnumConsentChannel.Sms, "SMS"),
                (EnumConsentChannel.Email, "E-posta"),
                (EnumConsentChannel.WhatsApp, "WhatsApp"),
                (EnumConsentChannel.Push, "Push Bildirimi")),

            [typeof(EnumConsentPurpose)] = Map(
                (EnumConsentPurpose.Transactional, "İşlemsel"),
                (EnumConsentPurpose.Marketing, "Pazarlama"),
                (EnumConsentPurpose.Analytics, "Analitik")),

            [typeof(EnumCustomerPackageStatus)] = Map(
                (EnumCustomerPackageStatus.Active, "Aktif"),
                (EnumCustomerPackageStatus.Expired, "Süresi Doldu"),
                (EnumCustomerPackageStatus.Exhausted, "Tükendi"),
                (EnumCustomerPackageStatus.Cancelled, "İptal Edildi")),

            [typeof(EnumDevicePlatform)] = Map(
                (EnumDevicePlatform.Android, "Android"),
                (EnumDevicePlatform.Ios, "iOS")),

            [typeof(EnumEmployeePermission)] = Map(
                (EnumEmployeePermission.CanListEmployees, "Çalışanları Listeleme"),
                (EnumEmployeePermission.CanCreateEmployee, "Çalışan Ekleme"),
                (EnumEmployeePermission.CanCreateEmployeeAccount, "Çalışan Hesabı Oluşturma"),
                (EnumEmployeePermission.CanEditAllWorkingHours, "Tüm Çalışma Saatlerini Düzenleme"),
                (EnumEmployeePermission.CanEditOwnWorkingHours, "Kendi Çalışma Saatlerini Düzenleme"),
                (EnumEmployeePermission.CanAddLeaveForOthers, "Başkası Adına İzin Ekleme"),
                (EnumEmployeePermission.CanRequestOwnLeave, "Kendi İzin Talebi"),
                (EnumEmployeePermission.CanEditOthersLeaves, "Başkalarının İzinlerini Düzenleme"),
                (EnumEmployeePermission.CanEditOwnLeaves, "Kendi İzinlerini Düzenleme"),
                (EnumEmployeePermission.CanEditOthersSpecialHours, "Başkalarının Özel Saatlerini Düzenleme"),
                (EnumEmployeePermission.CanEditOwnSpecialHours, "Kendi Özel Saatlerini Düzenleme")),

            [typeof(EnumGender)] = Map(
                (EnumGender.Male, "Erkek"),
                (EnumGender.Female, "Kadın"),
                (EnumGender.Other, "Diğer"),
                (EnumGender.PreferNotToSay, "Belirtmek İstemiyorum")),

            [typeof(EnumImportRowStatus)] = Map(
                (EnumImportRowStatus.Pending, "Beklemede"),
                (EnumImportRowStatus.Imported, "Aktarıldı"),
                (EnumImportRowStatus.SkippedDuplicate, "Yinelenen Kayıt Atlandı"),
                (EnumImportRowStatus.Failed, "Başarısız")),

            [typeof(EnumImportStatus)] = Map(
                (EnumImportStatus.Uploaded, "Yüklendi"),
                (EnumImportStatus.Mapping, "Eşleştirme Bekliyor"),
                (EnumImportStatus.Approved, "Onaylandı"),
                (EnumImportStatus.Processing, "İşleniyor"),
                (EnumImportStatus.Completed, "Tamamlandı"),
                (EnumImportStatus.Failed, "Başarısız")),

            [typeof(EnumLanguage)] = Map(
                (EnumLanguage.Turkish, "Türkçe"),
                (EnumLanguage.English, "İngilizce"),
                (EnumLanguage.German, "Almanca"),
                (EnumLanguage.French, "Fransızca"),
                (EnumLanguage.Spanish, "İspanyolca"),
                (EnumLanguage.Arabic, "Arapça"),
                (EnumLanguage.Russian, "Rusça")),

            [typeof(EnumNotificationType)] = Map(
                (EnumNotificationType.AppointmentReminder, "Randevu Hatırlatma"),
                (EnumNotificationType.AppointmentConfirmation, "Randevu Onayı"),
                (EnumNotificationType.AppointmentCancellation, "Randevu İptali"),
                (EnumNotificationType.AppointmentReschedule, "Randevu Yeniden Planlama"),
                (EnumNotificationType.Promotional, "Promosyon"),
                (EnumNotificationType.System, "Sistem"),
                (EnumNotificationType.ReviewRequest, "Yorum İsteği"),
                (EnumNotificationType.BusinessVerification, "İşletme Doğrulama"),
                (EnumNotificationType.AppointmentCompleted, "Randevu Tamamlama"),
                (EnumNotificationType.AppointmentNoShow, "Randevu Gelmedi"),
                (EnumNotificationType.PaymentReminder, "Ödeme Hatırlatma"),
                (EnumNotificationType.PaymentConfirmation, "Ödeme Onayı"),
                (EnumNotificationType.PaymentCancellation, "Ödeme İptali"),
                (EnumNotificationType.NewReview, "Yeni Yorum"),
                (EnumNotificationType.FavoriteReminder, "Favori Hatırlatma"),
                (EnumNotificationType.BusinessFollow, "İşletme Takip"),
                (EnumNotificationType.Security, "Güvenlik"),
                (EnumNotificationType.NewMessage, "Yeni Mesaj"),
                (EnumNotificationType.CancellationWarning, "İptal Uyarısı"),
                (EnumNotificationType.Subscription, "Abonelik"),
                (EnumNotificationType.SpecialDay, "Özel Gün"),
                (EnumNotificationType.Emergency, "Acil Durum"),
                (EnumNotificationType.Report, "Rapor")),

            [typeof(EnumPackageUsageStatus)] = Map(
                (EnumPackageUsageStatus.Active, "Aktif"),
                (EnumPackageUsageStatus.Cancelled, "İptal Edildi")),

            [typeof(EnumPackageUsageType)] = Map(
                (EnumPackageUsageType.Reservation, "Rezervasyon"),
                (EnumPackageUsageType.Consumption, "Tüketim"),
                (EnumPackageUsageType.Release, "Serbest Bırakma"),
                (EnumPackageUsageType.Refund, "İade")),

            [typeof(EnumPaymentMethod)] = Map(
                (EnumPaymentMethod.Cash, "Nakit"),
                (EnumPaymentMethod.BankCard, "Banka Kartı"),
                (EnumPaymentMethod.Transfer, "Havale/EFT"),
                (EnumPaymentMethod.Online, "Online Ödeme"),
                (EnumPaymentMethod.GiftCard, "Hediye Çeki"),
                (EnumPaymentMethod.PackageCredit, "Paket Kredisi")),

            [typeof(EnumRecoveredSlotStatus)] = Map(
                (EnumRecoveredSlotStatus.Open, "Açık"),
                (EnumRecoveredSlotStatus.Rebooked, "Yeniden Dolduruldu"),
                (EnumRecoveredSlotStatus.Lost, "Kaybedildi")),

            [typeof(EnumReengagementStatus)] = Map(
                (EnumReengagementStatus.Eligible, "Uygun"),
                (EnumReengagementStatus.Notified, "Bildirildi"),
                (EnumReengagementStatus.Converted, "Dönüştürüldü"),
                (EnumReengagementStatus.Suppressed, "Engellendi"),
                (EnumReengagementStatus.Cooldown, "Bekleme Süresinde")),

            [typeof(EnumSaleItemType)] = Map(
                (EnumSaleItemType.Service, "Hizmet"),
                (EnumSaleItemType.Product, "Ürün")),

            [typeof(EnumSaleStatus)] = Map(
                (EnumSaleStatus.Pending, "Beklemede"),
                (EnumSaleStatus.Completed, "Tamamlandı"),
                (EnumSaleStatus.Cancelled, "İptal Edildi"),
                (EnumSaleStatus.Refunded, "İade Edildi")),

            [typeof(EnumStockMovementType)] = Map(
                (EnumStockMovementType.PurchaseIn, "Satın Alma Girişi"),
                (EnumStockMovementType.SaleOut, "Satış Çıkışı"),
                (EnumStockMovementType.ServiceConsumption, "Hizmet Tüketimi"),
                (EnumStockMovementType.Waste, "Zayiat"),
                (EnumStockMovementType.CustomerReturn, "Müşteri İadesi"),
                (EnumStockMovementType.StockCountAdjustment, "Sayım Düzeltmesi"),
                (EnumStockMovementType.SupplierReturn, "Tedarikçiye İade")),

            [typeof(EnumSubscriptionStatus)] = Map(
                (EnumSubscriptionStatus.Active, "Aktif"),
                (EnumSubscriptionStatus.Expired, "Süresi Doldu"),
                (EnumSubscriptionStatus.Cancelled, "İptal Edildi"),
                (EnumSubscriptionStatus.Trial, "Deneme"),
                (EnumSubscriptionStatus.PastDue, "Ödeme Gecikti"),
                (EnumSubscriptionStatus.Suspended, "Askıya Alındı")),

            [typeof(EnumSubscriptionPaymentStatus)] = Map(
                (EnumSubscriptionPaymentStatus.Pending, "Beklemede"),
                (EnumSubscriptionPaymentStatus.Paid, "Ödendi"),
                (EnumSubscriptionPaymentStatus.Failed, "Başarısız"),
                (EnumSubscriptionPaymentStatus.Refunded, "İade Edildi"),
                (EnumSubscriptionPaymentStatus.PartiallyRefunded, "Kısmen İade Edildi")),

            [typeof(EnumInvoiceStatus)] = Map(
                (EnumInvoiceStatus.NotRequired, "Gerekmiyor"),
                (EnumInvoiceStatus.Pending, "Fatura Bekliyor"),
                (EnumInvoiceStatus.Queued, "Kuyrukta"),
                (EnumInvoiceStatus.Invoiced, "Faturalandırıldı"),
                (EnumInvoiceStatus.Failed, "Fatura Başarısız")),

            [typeof(EnumMandateStatus)] = Map(
                (EnumMandateStatus.PendingProviderSetup, "Sağlayıcı Kurulumu Bekliyor"),
                (EnumMandateStatus.Active, "Aktif"),
                (EnumMandateStatus.Cancelled, "İptal Edildi"),
                (EnumMandateStatus.Failed, "Başarısız")),

            [typeof(EnumTimeOffStatus)] = Map(
                (EnumTimeOffStatus.Pending, "Onay Bekliyor"),
                (EnumTimeOffStatus.Approved, "Onaylandı"),
                (EnumTimeOffStatus.Cancelled, "İptal Edildi"),
                (EnumTimeOffStatus.Rejected, "Reddedildi")),

            [typeof(EnumTimeOffType)] = Map(
                (EnumTimeOffType.Vacation, "Yıllık İzin"),
                (EnumTimeOffType.SickLeave, "Hastalık İzni"),
                (EnumTimeOffType.PersonalLeave, "Mazeret İzni"),
                (EnumTimeOffType.PublicHoliday, "Resmi Tatil"),
                (EnumTimeOffType.UnpaidLeave, "Ücretsiz İzin"),
                (EnumTimeOffType.Other, "Diğer")),

            [typeof(EnumTrackingEventType)] = Map(
                (EnumTrackingEventType.LinkOpened, "Bağlantı Açıldı"),
                (EnumTrackingEventType.ServiceViewed, "Hizmet Görüntülendi"),
                (EnumTrackingEventType.AppointmentRequested, "Randevu Talebi Oluşturuldu"),
                (EnumTrackingEventType.AppointmentConfirmed, "Randevu Onaylandı"),
                (EnumTrackingEventType.AppointmentCompleted, "Randevu Tamamlandı"),
                (EnumTrackingEventType.PaymentReceived, "Ödeme Alındı")),

            [typeof(EnumTrackingTargetType)] = Map(
                (EnumTrackingTargetType.Business, "İşletme"),
                (EnumTrackingTargetType.Service, "Hizmet"),
                (EnumTrackingTargetType.Employee, "Çalışan"),
                (EnumTrackingTargetType.Campaign, "Kampanya"),
                (EnumTrackingTargetType.Branch, "Şube")),

            [typeof(EnumUserRole)] = Map(
                (EnumUserRole.Customer, "Müşteri"),
                (EnumUserRole.BusinessOwner, "İşletme Sahibi"),
                (EnumUserRole.Admin, "Yönetici"),
                (EnumUserRole.SuperAdmin, "Süper Yönetici"),
                (EnumUserRole.Employee, "Çalışan"),
                (EnumUserRole.Moderator, "Moderatör"),
                (EnumUserRole.Support, "Destek"),
                (EnumUserRole.PlatformAdmin, "Platform Yöneticisi"),
                (EnumUserRole.FinanceAdmin, "Finans Yöneticisi"),
                (EnumUserRole.SupportAgent, "Destek Temsilcisi"),
                (EnumUserRole.MarketingAdmin, "Pazarlama Yöneticisi"),
                (EnumUserRole.ContentManager, "İçerik Yöneticisi"),
                (EnumUserRole.Auditor, "Denetçi"),
                (EnumUserRole.ReadOnlyAnalyst, "Salt Okunur Analist")),

            [typeof(EnumWaitlistEntryStatus)] = Map(
                (EnumWaitlistEntryStatus.Active, "Aktif"),
                (EnumWaitlistEntryStatus.Fulfilled, "Karşılandı"),
                (EnumWaitlistEntryStatus.Cancelled, "İptal Edildi"),
                (EnumWaitlistEntryStatus.Expired, "Süresi Doldu")),

            [typeof(EnumWaitlistOfferStatus)] = Map(
                (EnumWaitlistOfferStatus.Pending, "Beklemede"),
                (EnumWaitlistOfferStatus.Accepted, "Kabul Edildi"),
                (EnumWaitlistOfferStatus.Declined, "Reddedildi"),
                (EnumWaitlistOfferStatus.Expired, "Süresi Doldu"),
                (EnumWaitlistOfferStatus.Superseded, "Geçersiz Kılındı")),
        };
    }

    private static IReadOnlyDictionary<int, string> Map(params (object Value, string Text)[] entries)
    {
        var map = new Dictionary<int, string>(entries.Length);
        foreach (var (value, text) in entries)
            map[Convert.ToInt32(value, CultureInfo.InvariantCulture)] = text;
        return map;
    }
}
