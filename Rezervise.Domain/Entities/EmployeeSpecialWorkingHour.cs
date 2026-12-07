using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities
{
    /// <summary>
    /// Çalışanın haftalık takvimini geçersiz kılan tarih bazlı özel çalışma
    /// saati (schedule override) veya kapalılık kaydı. Örneğin normalde
    /// 09:00-18:00 çalışan biri için 20 Aralık'ta 10:00-15:00 tanımlanabilir.
    /// O tarihte haftalık takvim yerine bu kayıt geçerlidir; kayıt yoksa
    /// normal haftalık çalışma saatleri kullanılır.
    /// </summary>
    public class EmployeeSpecialWorkingHour : BaseEntity
    {
        public Guid EmployeeId { get; private set; }
        public Employee Employee { get; private set; }

        /// <summary>Yerel takvim günü (saat bilgisi taşımaz).</summary>
        public DateTime Date { get; private set; }

        public TimeSpan StartTime { get; private set; }
        public TimeSpan EndTime { get; private set; }

        /// <summary>Özel gün için mola başlangıcı (opsiyonel).</summary>
        public TimeSpan? BreakStartTime { get; private set; }

        /// <summary>Özel gün için mola bitişi (opsiyonel).</summary>
        public TimeSpan? BreakEndTime { get; private set; }

        public bool IsClosed { get; private set; }

        /// <summary>
        /// Kaydın onay durumu. Yönetici tarafından oluşturulan kayıtlar
        /// doğrudan onaylıdır; çalışanın kendi oluşturduğu kayıtlar yönetici
        /// onayı gerektiğinde <see cref="EnumApprovalStatus.Pending"/> başlar
        /// ve onaylanana kadar müsaitlik hesabına dahil edilmez.
        /// </summary>
        public EnumApprovalStatus Status { get; private set; }

        /// <summary>Onaylayan yöneticinin kullanıcı kimliği.</summary>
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

        /// <summary>Kayıt müsaitlik hesabında kullanılabilir mi?</summary>
        public bool IsApproved => Status == EnumApprovalStatus.Approved;

        /// <summary>Kayıt yönetici onayı bekliyor mu?</summary>
        public bool IsPending => Status == EnumApprovalStatus.Pending;

        private EmployeeSpecialWorkingHour() { }

        public EmployeeSpecialWorkingHour(
            Guid employeeId,
            DateTime date,
            TimeSpan startTime,
            TimeSpan endTime,
            TimeSpan? breakStartTime = null,
            TimeSpan? breakEndTime = null)
            : this(Guid.NewGuid(), employeeId, date, startTime, endTime, breakStartTime, breakEndTime)
        {
        }

        public EmployeeSpecialWorkingHour(
            Guid id,
            Guid employeeId,
            DateTime date,
            TimeSpan startTime,
            TimeSpan endTime,
            TimeSpan? breakStartTime = null,
            TimeSpan? breakEndTime = null)
            : base(id)
        {
            if (employeeId == Guid.Empty)
                throw new ArgumentException("Çalışan ID boş olamaz.", nameof(employeeId));

            EmployeeId = employeeId;
            Date = date.Date;
            IsClosed = false;
            Status = EnumApprovalStatus.Approved;

            SetWorkingHours(startTime, endTime);
            SetBreakTime(breakStartTime, breakEndTime);
        }

        public void SetDate(DateTime date)
        {
            Date = date.Date;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Tarih, saat aralığı ve kapalılık bilgisini tek çağrıda günceller.
        /// Kapalı günlerde saat aralığı yok sayılır.
        /// </summary>
        public void Update(DateTime date, TimeSpan startTime, TimeSpan endTime, bool isClosed)
        {
            Update(date, startTime, endTime, isClosed, null, null);
        }

        /// <summary>
        /// Tarih, saat aralığı, kapalılık ve mola bilgisini tek çağrıda günceller.
        /// Kapalı günlerde saat aralığı ve mola yok sayılır.
        /// </summary>
        public void Update(
            DateTime date,
            TimeSpan startTime,
            TimeSpan endTime,
            bool isClosed,
            TimeSpan? breakStartTime,
            TimeSpan? breakEndTime)
        {
            SetDate(date);

            if (isClosed)
            {
                BreakStartTime = null;
                BreakEndTime = null;
                Close();
                return;
            }

            SetWorkingHours(startTime, endTime);
            SetBreakTime(breakStartTime, breakEndTime);
            Open();
        }

        public void SetWorkingHours(TimeSpan startTime, TimeSpan endTime)
        {
            if (startTime >= endTime)
                throw new DomainException("Başlangıç saati bitiş saatinden önce olmalıdır.");

            if (startTime.TotalHours < 0 || endTime.TotalHours > 24)
                throw new DomainException("Saatler 00:00-24:00 arasında olmalıdır.");

            StartTime = startTime;
            EndTime = endTime;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Close()
        {
            IsClosed = true;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Open()
        {
            IsClosed = false;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Çalışanın kendi düzenlemesi sonrası kaydı yönetici onayına düşürür.
        /// Onaylanana kadar kayıt müsaitlik hesabına dahil edilmez.
        /// </summary>
        public void SubmitForApproval()
        {
            if (Status == EnumApprovalStatus.Rejected)
                throw new DomainException("Reddedilmiş kayıt yeniden onaya gönderilemez.");

            Status = EnumApprovalStatus.Pending;
            ApprovedBy = null;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Kaydı yönetici onayına düşürür (onaylı kayıtlar dahil).</summary>
        public void ResetToPending() => SubmitForApproval();

        /// <summary>Kaydı onaylar; onaylayan kullanıcı kimliği saklanır.</summary>
        public void Approve(string approvedBy)
        {
            if (Status == EnumApprovalStatus.Rejected)
                throw new DomainException("Reddedilmiş kayıt onaylanamaz.");

            Status = EnumApprovalStatus.Approved;
            ApprovedBy = approvedBy;
            UpdatedAt = DateTime.UtcNow;
        }

        // ===== ONAY AKISI =====
        // Izin (EmployeeTimeOff) ile ayni durum makinesi: onay sarti varsa
        // Pending, yoksa dogrudan Approved.

        /// <summary>
        /// Kaydi onay akisina sokar. <paramref name="requiresApproval"/> false ise
        /// kayit dogrudan onayli kabul edilir (isletme sahibinin islemi gibi).
        /// </summary>
        /// <param name="requiresApproval">Isletme yoneticisinin belirledigi onay sarti.</param>
        /// <param name="requestedByUserId">Talebi olusturan kullanici kimligi.</param>
        /// <exception cref="DomainException">Reddedilmis kayit yeniden gonderilirse.</exception>
        public void Submit(bool requiresApproval, Guid? requestedByUserId)
        {
            if (Status == EnumApprovalStatus.Rejected)
                throw new DomainException("Reddedilmiş kayıt yeniden onaya gönderilemez.");

            RequiresApproval = requiresApproval;
            RequestedByUserId = requestedByUserId;
            ReviewedByUserId = null;
            ReviewedAt = null;
            RejectionReason = null;

            if (requiresApproval)
            {
                Status = EnumApprovalStatus.Pending;
                ApprovedBy = null;
            }
            else
            {
                // Onay sarti yok: kayit dogrudan onayli sayilir.
                Status = EnumApprovalStatus.Approved;
                ApprovedBy = requestedByUserId?.ToString();
            }

            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Onay bekleyen kaydi onaylar ve inceleyen yoneticiyi kaydeder.
        /// </summary>
        /// <param name="reviewerUserId">Onaylayan yoneticinin kullanici kimligi.</param>
        /// <exception cref="DomainException">Durum Pending degilse.</exception>
        public void Approve(Guid reviewerUserId)
        {
            if (Status != EnumApprovalStatus.Pending)
                throw new DomainException("SpecialWorkingHour.InvalidStatusTransition");

            Status = EnumApprovalStatus.Approved;
            ApprovedBy = reviewerUserId.ToString();
            ReviewedByUserId = reviewerUserId;
            ReviewedAt = DateTime.UtcNow;
            RejectionReason = null;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Onay bekleyen kaydi gerekceyle reddeder.
        /// </summary>
        /// <param name="reviewerUserId">Reddeden yoneticinin kullanici kimligi.</param>
        /// <param name="reason">Reddetme gerekcesi; bos olamaz.</param>
        /// <exception cref="DomainException">Durum Pending degilse veya gerekce bossa.</exception>
        public void Reject(Guid reviewerUserId, string reason)
        {
            if (Status != EnumApprovalStatus.Pending)
                throw new DomainException("SpecialWorkingHour.InvalidStatusTransition");

            if (string.IsNullOrWhiteSpace(reason))
                throw new DomainException("SpecialWorkingHour.RejectionReasonRequired");

            Status = EnumApprovalStatus.Rejected;
            ReviewedByUserId = reviewerUserId;
            ReviewedAt = DateTime.UtcNow;
            RejectionReason = reason.Trim();
            ApprovedBy = null;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Kaydi iptal eder ve soft-delete uygular.
        /// </summary>
        /// <param name="actorUserId">Iptal eden kullanicinin kimligi.</param>
        public void Cancel(Guid actorUserId)
        {
            ReviewedByUserId = actorUserId;
            ReviewedAt = DateTime.UtcNow;
            ApprovedBy = null;
            SoftDelete();
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Kaydi duzenler ve onay durumunu kurala gore yeniden belirler.
        /// Onayli kayit: isletme sahibi duzenlerse onayli kalir, calisan
        /// duzenlerse tekrar onaya duser. Onay bekleyen kayit beklemede kalir.
        /// </summary>
        /// <param name="date">Yeni tarih.</param>
        /// <param name="startTime">Yeni baslangic saati.</param>
        /// <param name="endTime">Yeni bitis saati.</param>
        /// <param name="isClosed">Gun kapali mi.</param>
        /// <param name="actorIsOwner">Duzenleyen isletme sahibi mi.</param>
        /// <param name="editorUserId">Duzenleyen kullanici kimligi.</param>
        /// <exception cref="DomainException">Tarih/saat gecersizse.</exception>
        public void Update(
            DateTime date,
            TimeSpan startTime,
            TimeSpan endTime,
            bool isClosed,
            bool actorIsOwner,
            Guid editorUserId)
        {
            Update(date, startTime, endTime, isClosed);

            if (Status == EnumApprovalStatus.Approved)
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
                    Status = EnumApprovalStatus.Pending;
                    ApprovedBy = null;
                    ReviewedByUserId = null;
                    ReviewedAt = null;
                }
            }

            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Kaydı reddeder ve soft-delete eder.</summary>
        public void Reject()
        {
            if (Status == EnumApprovalStatus.Rejected)
                return;

            Status = EnumApprovalStatus.Rejected;
            ApprovedBy = null;
            SoftDelete();
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Özel gün molasını ayarlar. Mola, özel çalışma saatleri içinde
        /// kalmalıdır; iki değerden biri null ise mola kaldırılır.
        /// </summary>
        public void SetBreakTime(TimeSpan? breakStart, TimeSpan? breakEnd)
        {
            if (breakStart.HasValue && breakEnd.HasValue)
            {
                if (breakStart.Value >= breakEnd.Value)
                    throw new DomainException("Mola başlangıcı mola bitişinden önce olmalıdır.");

                if (breakStart.Value < StartTime || breakEnd.Value > EndTime)
                    throw new DomainException("Mola, çalışma saatleri içinde olmalıdır.");
            }

            BreakStartTime = breakStart;
            BreakEndTime = breakEnd;
            UpdatedAt = DateTime.UtcNow;
        }

        public bool IsWithinWorkingHours(DateTime dateTime)
        {
            if (IsClosed)
                return false;

            var timeOfDay = dateTime.TimeOfDay;
            return timeOfDay >= StartTime && timeOfDay < EndTime;
        }

        public bool IsWithinWorkingHours(DateTime start, DateTime end)
        {
            if (IsClosed || start >= end)
                return false;

            if (start.TimeOfDay < StartTime)
                return false;

            if (EndTime >= TimeSpan.FromHours(24))
            {
                if (start.Date == end.Date)
                    return true;

                return end == start.Date.AddDays(1) && end.TimeOfDay == TimeSpan.Zero;
            }

            return start.Date == end.Date && end.TimeOfDay <= EndTime;
        }

        public bool OverlapsBreak(DateTime start, DateTime end)
        {
            if (!BreakStartTime.HasValue || !BreakEndTime.HasValue || start >= end)
                return false;

            var isMidnightEnd = end == start.Date.AddDays(1) && end.TimeOfDay == TimeSpan.Zero;
            if (start.Date != end.Date && !isMidnightEnd)
                return false;

            return start.TimeOfDay < BreakEndTime.Value &&
                   (end.TimeOfDay > BreakStartTime.Value || isMidnightEnd);
        }
    }
}
