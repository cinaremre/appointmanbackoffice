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

        /// <summary>Geriye dönük uyumluluk: onaylı ise true.</summary>
        public bool IsApproved => Status == EnumTimeOffStatus.Approved;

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
