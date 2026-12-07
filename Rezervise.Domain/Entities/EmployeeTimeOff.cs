using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    public class EmployeeTimeOff : BaseEntity
    {
        public Guid EmployeeId { get; private set; }
        public Employee Employee { get; private set; }

        /// <summary>İznin ait olduğu işletme (denormalize; filtreleme/yetki kolaylığı).</summary>
        public Guid BusinessId { get; private set; }

        /// <summary>Başlangıç (işletme yerel duvar saati).</summary>
        public DateTime StartDate { get; private set; }

        /// <summary>Bitiş (işletme yerel duvar saati).</summary>
        public DateTime EndDate { get; private set; }

        /// <summary>Tam gün izin mi, saatlik izin mi?</summary>
        public bool IsFullDay { get; private set; }

        public EnumTimeOffType Type { get; private set; }
        public string? Reason { get; private set; }

        /// <summary>İznin yaşam döngüsü durumu.</summary>
        public EnumTimeOffStatus Status { get; private set; }

        /// <summary>İzni oluşturan kullanıcı.</summary>
        public Guid CreatedByUserId { get; private set; }

        public string? ApprovedBy { get; private set; }

        /// <summary>
        /// Kayıt oluşturulurken/düzenlenirken yönetici onayı gerekip gerekmediği.
        /// İşletme yöneticisinin yetki ayarında seçtiği değer burada saklanır.
        /// </summary>
        public bool RequiresApproval { get; private set; }

        /// <summary>Talebi oluşturan kullanıcı (çalışan veya yönetici).</summary>
        public Guid? RequestedByUserId { get; private set; }

        /// <summary>Talebi inceleyen (onaylayan/reddeden) yönetici.</summary>
        public Guid? ReviewedByUserId { get; private set; }

        /// <summary>Talebin incelenme zamanı.</summary>
        public DateTime? ReviewedAt { get; private set; }

        /// <summary>Reddetme gerekçesi (yalnızca Rejected durumunda dolu).</summary>
        public string? RejectionReason { get; private set; }

        /// <summary>Geriye dönük uyumluluk: onaylı ise true.</summary>
        public bool IsApproved => Status == EnumTimeOffStatus.Approved;

        /// <summary>İzin onay bekliyor mu?</summary>
        public bool IsPending => Status == EnumTimeOffStatus.Pending;

        private EmployeeTimeOff() { }

        // Geriye dönük uyumluluk (mevcut çağıranlar için): tam gün değil, işletme/oluşturan
        // bilgisi boş. Uygulama katmanı her zaman dolu değerlerle tam kurucuyu kullanır.
        public EmployeeTimeOff(Guid employeeId, DateTime startDate, DateTime endDate,
            EnumTimeOffType type, string? reason = null)
            : this(Guid.NewGuid(), employeeId, Guid.Empty, startDate, endDate, false, type, Guid.Empty, reason)
        {
        }

        public EmployeeTimeOff(Guid id, Guid employeeId, DateTime startDate, DateTime endDate,
            EnumTimeOffType type, string? reason = null)
            : this(id, employeeId, Guid.Empty, startDate, endDate, false, type, Guid.Empty, reason)
        {
        }

        public EmployeeTimeOff(Guid employeeId, Guid businessId, DateTime startDate, DateTime endDate,
            bool isFullDay, EnumTimeOffType type, Guid createdByUserId, string? reason = null)
            : this(Guid.NewGuid(), employeeId, businessId, startDate, endDate, isFullDay, type, createdByUserId, reason)
        {
        }

        public EmployeeTimeOff(Guid id, Guid employeeId, Guid businessId, DateTime startDate, DateTime endDate,
            bool isFullDay, EnumTimeOffType type, Guid createdByUserId, string? reason = null)
            : base(id)
        {
            if (employeeId == Guid.Empty)
                throw new ArgumentException("Çalışan ID boş olamaz.", nameof(employeeId));

            if (startDate >= endDate)
                throw new DomainException("Başlangıç tarihi bitiş tarihinden önce olmalıdır.");

            EmployeeId = employeeId;
            BusinessId = businessId;
            StartDate = startDate;
            EndDate = endDate;
            IsFullDay = isFullDay;
            Type = type;
            CreatedByUserId = createdByUserId;
            Reason = reason;
            Status = EnumTimeOffStatus.Pending;
        }

        public void Approve(string approvedBy)
        {
            if (Status == EnumTimeOffStatus.Approved)
                throw new DomainException("İzin zaten onaylanmış.");

            if (Status == EnumTimeOffStatus.Cancelled || Status == EnumTimeOffStatus.Rejected)
                throw new DomainException("İptal edilmiş veya reddedilmiş izin onaylanamaz.");

            Status = EnumTimeOffStatus.Approved;
            ApprovedBy = approvedBy;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Reject()
        {
            if (Status == EnumTimeOffStatus.Approved)
                throw new DomainException("Onaylanmış izin reddedilemez.");

            Status = EnumTimeOffStatus.Rejected;
            SoftDelete();
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// İzni iptal eder (çalışan kendi iznini, yönetici her izni iptal edebilir).
        /// Onaylı izin de iptal edilebilir; kayıt soft-delete edilir.
        /// </summary>
        public void Cancel(string cancelledBy)
        {
            if (Status == EnumTimeOffStatus.Cancelled)
                return;

            Status = EnumTimeOffStatus.Cancelled;
            ApprovedBy = null;
            SoftDelete();
            UpdatedAt = DateTime.UtcNow;
        }

        public void Update(DateTime startDate, DateTime endDate, bool isFullDay, EnumTimeOffType type, string? reason)
        {
            if (startDate >= endDate)
                throw new DomainException("Başlangıç tarihi bitiş tarihinden önce olmalıdır.");

            if (reason != null && reason.Length > 500)
                throw new DomainException("Sebep 500 karakterden uzun olamaz.");

            StartDate = startDate;
            EndDate = endDate;
            IsFullDay = isFullDay;
            Type = type;
            Reason = reason;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Onaylı veya onay bekleyen izni yeniden onaya düşürür. Çalışan kendi
        /// iznini düzenlediğinde çağrılır; işletme sahibi düzenlemesinde
        /// kullanılmaz (sahip düzenlemesi onaylı kalır).
        /// </summary>
        public void ResetToPending()
        {
            if (Status == EnumTimeOffStatus.Cancelled || Status == EnumTimeOffStatus.Rejected)
                throw new DomainException("İptal edilmiş veya reddedilmiş izin onaya gönderilemez.");

            Status = EnumTimeOffStatus.Pending;
            ApprovedBy = null;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// İşletme sahibinin düzenlemesi sonrası izni onaylı duruma getirir.
        /// Zaten onaylıysa onaylayan bilgisini günceller.
        /// </summary>
        public void MarkApproved(string approvedBy)
        {
            if (Status == EnumTimeOffStatus.Cancelled || Status == EnumTimeOffStatus.Rejected)
                throw new DomainException("İptal edilmiş veya reddedilmiş izin onaylanamaz.");

            Status = EnumTimeOffStatus.Approved;
            ApprovedBy = approvedBy;
            UpdatedAt = DateTime.UtcNow;
        }

        // ===== ONAY AKISI =====
        // Asagidaki metotlar izin talebinin yasam dongusunu yonetir. Kural:
        // yonetici onayi gerekiyorsa Pending, gerekmiyorsa dogrudan Approved.

        /// <summary>
        /// Talebi onay akisina sokar. <paramref name="requiresApproval"/> false ise
        /// kayit dogrudan onayli kabul edilir (isletme sahibinin islemi gibi).
        /// </summary>
        /// <param name="requiresApproval">Isletme yoneticisinin belirledigi onay sarti.</param>
        /// <param name="requestedByUserId">Talebi olusturan kullanici kimligi.</param>
        /// <exception cref="DomainException">Iptal/reddedilmis kayit yeniden gonderilirse.</exception>
        public void Submit(bool requiresApproval, Guid? requestedByUserId)
        {
            if (Status == EnumTimeOffStatus.Cancelled || Status == EnumTimeOffStatus.Rejected)
                throw new DomainException("İptal edilmiş veya reddedilmiş izin onaya gönderilemez.");

            RequiresApproval = requiresApproval;
            RequestedByUserId = requestedByUserId;
            ReviewedByUserId = null;
            ReviewedAt = null;
            RejectionReason = null;

            if (requiresApproval)
            {
                Status = EnumTimeOffStatus.Pending;
                ApprovedBy = null;
            }
            else
            {
                // Onay sarti yok: talep dogrudan onayli sayilir.
                Status = EnumTimeOffStatus.Approved;
                ApprovedBy = requestedByUserId?.ToString();
            }

            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Onay bekleyen talebi onaylar ve inceleyen yoneticiyi kaydeder.
        /// Yalnizca Pending durumunda gecerlidir.
        /// </summary>
        /// <param name="reviewerUserId">Onaylayan yoneticinin kullanici kimligi.</param>
        /// <exception cref="DomainException">Durum Pending degilse.</exception>
        public void Approve(Guid reviewerUserId)
        {
            if (Status != EnumTimeOffStatus.Pending)
                throw new DomainException("TimeOff.InvalidStatusTransition");

            Status = EnumTimeOffStatus.Approved;
            ApprovedBy = reviewerUserId.ToString();
            ReviewedByUserId = reviewerUserId;
            ReviewedAt = DateTime.UtcNow;
            RejectionReason = null;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Onay bekleyen talebi gerekceyle reddeder.
        /// </summary>
        /// <param name="reviewerUserId">Reddeden yoneticinin kullanici kimligi.</param>
        /// <param name="reason">Reddetme gerekcesi; bos olamaz.</param>
        /// <exception cref="DomainException">Durum Pending degilse veya gerekce bossa.</exception>
        public void Reject(Guid reviewerUserId, string reason)
        {
            if (Status != EnumTimeOffStatus.Pending)
                throw new DomainException("TimeOff.InvalidStatusTransition");

            if (string.IsNullOrWhiteSpace(reason))
                throw new DomainException("TimeOff.RejectionReasonRequired");

            Status = EnumTimeOffStatus.Rejected;
            ReviewedByUserId = reviewerUserId;
            ReviewedAt = DateTime.UtcNow;
            RejectionReason = reason.Trim();
            ApprovedBy = null;
            UpdatedAt = DateTime.UtcNow;

            // Reddedilen izin kaydi müsaitlik hesabindan dusurulur; gecmis
            // kayit olarak korunur (soft delete) ve denetimde gorunur.
            SoftDelete();
        }

        /// <summary>
        /// Talebi iptal eder. Onayli kayit da iptal edilebilir.
        /// </summary>
        /// <param name="actorUserId">Iptal eden kullanicinin kimligi.</param>
        public void Cancel(Guid actorUserId)
        {
            if (Status == EnumTimeOffStatus.Cancelled)
                return;

            Status = EnumTimeOffStatus.Cancelled;
            ApprovedBy = null;
            ReviewedByUserId = actorUserId;
            ReviewedAt = DateTime.UtcNow;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Talebi duzenler ve onay durumunu kurala gore yeniden belirler.
        /// Onayli kayit: isletme sahibi duzenlerse onayli kalir, calisan
        /// duzenlerse tekrar onaya duser. Onay bekleyen kayit beklemede kalir.
        /// </summary>
        /// <param name="startDate">Yeni baslangic.</param>
        /// <param name="endDate">Yeni bitis.</param>
        /// <param name="isFullDay">Tam gun mu.</param>
        /// <param name="type">Izin turu.</param>
        /// <param name="reason">Sebep.</param>
        /// <param name="actorIsOwner">Duzenleyen isletme sahibi mi.</param>
        /// <param name="editorUserId">Duzenleyen kullanici kimligi.</param>
        /// <exception cref="DomainException">Tarih araligi veya sebep gecersizse.</exception>
        public void Update(
            DateTime startDate,
            DateTime endDate,
            bool isFullDay,
            EnumTimeOffType type,
            string? reason,
            bool actorIsOwner,
            Guid editorUserId)
        {
            if (startDate >= endDate)
                throw new DomainException("Başlangıç tarihi bitiş tarihinden önce olmalıdır.");

            if (reason != null && reason.Length > 500)
                throw new DomainException("Sebep 500 karakterden uzun olamaz.");

            StartDate = startDate;
            EndDate = endDate;
            IsFullDay = isFullDay;
            Type = type;
            Reason = reason;

            if (Status == EnumTimeOffStatus.Approved)
            {
                if (actorIsOwner)
                {
                    // Isletme sahibinin duzenlemesi onay gerektirmez.
                    ReviewedByUserId = editorUserId;
                    ReviewedAt = DateTime.UtcNow;
                }
                else
                {
                    // Calisanin duzenlemesi onayli kaydi tekrar onaya dusurur.
                    Status = EnumTimeOffStatus.Pending;
                    ApprovedBy = null;
                    ReviewedByUserId = null;
                    ReviewedAt = null;
                }
            }

            UpdatedAt = DateTime.UtcNow;
        }

        public void SetReason(string? reason)
        {
            if (reason != null && reason.Length > 500)
                throw new DomainException("Sebep 500 karakterden uzun olamaz.");

            Reason = reason;
            UpdatedAt = DateTime.UtcNow;
        }

        public bool IsDateWithinTimeOff(DateTime dateTime)
        {
            return dateTime >= StartDate && dateTime <= EndDate;
        }

        public bool OverlapsWith(DateTime start, DateTime end)
        {
            return StartDate < end && EndDate > start;
        }

        public int GetTotalDays()
        {
            return (EndDate.Date - StartDate.Date).Days + 1;
        }
    }
}
