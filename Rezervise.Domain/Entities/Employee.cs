using Rezervise.Domain.Enums;
using Rezervise.Domain.Events.Employee;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.ValueObjects;

namespace Rezervise.Domain.Entities
{
    public class Employee : BaseEntity
    {
        // Kişisel bilgiler
        public string FirstName { get; private set; }
        public string LastName { get; private set; }
        public string? Title { get; private set; }
        public string? Bio { get; private set; }
        public string? ProfilePictureUrl { get; private set; }

        // İletişim
        public PhoneNumber PhoneNumber { get; private set; }
        public Email? Email { get; private set; }

        // İşletme ilişkisi
        public Guid BusinessId { get; private set; }
        public Business Business { get; private set; }

        // Kullanıcı ilişkisi (opsiyonel)
        public Guid? UserId { get; private set; }
        public User? User { get; private set; }

        // Durum
        public bool IsActive { get; private set; }
        public bool IsAvailableForBooking { get; private set; }
        public int DisplayOrder { get; private set; }

        /// <summary>
        /// İşten ayrılma anı (UTC). Doluysa kayıt yeniden aktifleştirilemez;
        /// yeniden işe alımda yeni personel kaydı oluşturulur.
        /// </summary>
        public DateTime? DeactivatedAt { get; private set; }

        /// <summary>İşten ayrılma gerekçesi (opsiyonel).</summary>
        public string? DeactivationReason { get; private set; }

        // ===== YETKİLENDİRME =====
        // İşletme yöneticisi tarafından çalışan bazında verilen/iptal edilen
        // self-servis yetkileri. Varsayılan olarak tümü kapalıdır; yönetici
        // açıkça yetki verir. Yönetici (işletme sahibi) bu bayraklardan
        // bağımsız olarak tüm işlemleri yapabilir.

        /// <summary>Çalışan listesini görüntüleme yetkisi.</summary>
        public bool CanListEmployees { get; private set; }

        /// <summary>Kendi haftalık çalışma saatlerini düzenleme yetkisi.</summary>
        public bool CanManageOwnWorkingHours { get; private set; }

        /// <summary>Kendi izinlerini oluşturma/düzenleme yetkisi.</summary>
        public bool CanManageOwnTimeOffs { get; private set; }

        /// <summary>Kendi özel çalışma saatlerini düzenleme yetkisi.</summary>
        public bool CanManageOwnSpecialWorkingHours { get; private set; }

        /// <summary>
        /// Çalışan kendi özel çalışma saatini değiştirdiğinde yönetici onayı
        /// gerekip gerekmediği. Yetki verilirken yönetici tarafından seçilir.
        /// </summary>
        public bool SpecialWorkingHourApprovalRequired { get; private set; }

        /// <summary>İşletmeye yeni çalışan ekleme yetkisi.</summary>
        public bool CanCreateEmployee { get; private set; }

        /// <summary>Çalışan için giriş hesabı (kullanıcı + şifre) oluşturma yetkisi.</summary>
        public bool CanCreateEmployeeAccount { get; private set; }

        /// <summary>Tüm çalışanların haftalık çalışma saatlerini düzenleme yetkisi.</summary>
        public bool CanEditAllWorkingHours { get; private set; }

        /// <summary>Başka çalışan adına izin oluşturma yetkisi.</summary>
        public bool CanAddLeaveForOthers { get; private set; }

        /// <summary>Başka çalışanın izinlerini düzenleme yetkisi.</summary>
        public bool CanEditOthersLeaves { get; private set; }

        /// <summary>Başka çalışanın özel çalışma saatlerini düzenleme yetkisi.</summary>
        public bool CanEditOthersSpecialHours { get; private set; }

        /// <summary>
        /// Kendi izin kayıtlarını (oluşturulmuş talepleri) düzenleme yetkisi.
        /// İzin talep etme yetkisinden (CanManageOwnTimeOffs) bağımsızdır.
        /// </summary>
        public bool CanEditOwnLeaves { get; private set; }

        /// <summary>
        /// Çalışan kendi iznini oluşturduğunda/düzenlediğinde yönetici onayı
        /// gerekip gerekmediği. Yetki verilirken yönetici tarafından seçilir.
        /// </summary>
        public bool RequireApprovalForOwnLeave { get; private set; }

        // Navigation Properties
        private readonly List<EmployeeService> _employeeServices = new();
        public IReadOnlyCollection<EmployeeService> EmployeeServices => _employeeServices.AsReadOnly();

        private readonly List<EmployeeWorkingHour> _workingHours = new();
        public IReadOnlyCollection<EmployeeWorkingHour> WorkingHours => _workingHours.AsReadOnly();

        private readonly List<EmployeeTimeOff> _timeOffs = new();
        public IReadOnlyCollection<EmployeeTimeOff> TimeOffs => _timeOffs.AsReadOnly();

        private readonly List<Appointment> _appointments = new();
        public IReadOnlyCollection<Appointment> Appointments => _appointments.AsReadOnly();

        private Employee() { } // EF Core

        public Employee(string firstName, string lastName, PhoneNumber phoneNumber, Guid businessId)
            : this(Guid.NewGuid(), firstName, lastName, phoneNumber, businessId)
        {
        }

        public Employee(Guid id, string firstName, string lastName, PhoneNumber phoneNumber, Guid businessId)
            : base(id)
        {
            if (string.IsNullOrWhiteSpace(firstName))
                throw new DomainException("Çalışan adı boş olamaz.");

            if (string.IsNullOrWhiteSpace(lastName))
                throw new DomainException("Çalışan soyadı boş olamaz.");

            if (businessId == Guid.Empty)
                throw new ArgumentException("İşletme ID boş olamaz.", nameof(businessId));

            SetFirstName(firstName);
            SetLastName(lastName);
            PhoneNumber = phoneNumber ?? throw new ArgumentNullException(nameof(phoneNumber));
            BusinessId = businessId;
            IsActive = true;
            IsAvailableForBooking = true;
            DisplayOrder = 0;
            DeactivatedAt = null;
            DeactivationReason = null;

            CanListEmployees = false;
            CanManageOwnWorkingHours = false;
            CanManageOwnTimeOffs = false;
            CanManageOwnSpecialWorkingHours = false;
            SpecialWorkingHourApprovalRequired = true;

            CanCreateEmployee = false;
            CanCreateEmployeeAccount = false;
            CanEditAllWorkingHours = false;
            CanAddLeaveForOthers = false;
            CanEditOthersLeaves = false;
            CanEditOthersSpecialHours = false;
            CanEditOwnLeaves = false;
            RequireApprovalForOwnLeave = true;

            AddDomainEvent(new EmployeeCreatedEvent(Id, BusinessId, GetFullName()));
        }

        public void SetFirstName(string firstName)
        {
            if (string.IsNullOrWhiteSpace(firstName))
                throw new DomainException("Çalışan adı boş olamaz.");

            if (firstName.Length < 2 || firstName.Length > 50)
                throw new DomainException("Çalışan adı 2-50 karakter arasında olmalıdır.");

            FirstName = firstName.Trim();
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetLastName(string lastName)
        {
            if (string.IsNullOrWhiteSpace(lastName))
                throw new DomainException("Çalışan soyadı boş olamaz.");

            if (lastName.Length < 2 || lastName.Length > 50)
                throw new DomainException("Çalışan soyadı 2-50 karakter arasında olmalıdır.");

            LastName = lastName.Trim();
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetTitle(string? title)
        {
            if (title != null && title.Length > 100)
                throw new DomainException("Unvan 100 karakterden uzun olamaz.");

            Title = title;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetBio(string? bio)
        {
            if (bio != null && bio.Length > 500)
                throw new DomainException("Biyografi 500 karakterden uzun olamaz.");

            Bio = bio;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetProfilePicture(string? url)
        {
            ProfilePictureUrl = url;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetEmail(Email? email)
        {
            Email = email;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetPhoneNumber(PhoneNumber phoneNumber)
        {
            PhoneNumber = phoneNumber ?? throw new ArgumentNullException(nameof(phoneNumber));
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetDisplayOrder(int order)
        {
            if (order < 0)
                throw new DomainException("Sıralama numarası negatif olamaz.");

            DisplayOrder = order;
            UpdatedAt = DateTime.UtcNow;
        }

        public void Activate()
        {
            if (DeactivatedAt.HasValue)
                throw new DomainException(
                    "İşten ayrılan personel yeniden aktifleştirilemez. Yeni personel kaydı oluşturun.");

            if (IsActive)
                return;

            IsActive = true;
            UpdatedAt = DateTime.UtcNow;

            AddDomainEvent(new EmployeeActivatedEvent(Id, BusinessId, GetFullName()));
        }

        public void Deactivate(string? reason = null)
        {
            if (!IsActive)
                return;

            IsActive = false;
            IsAvailableForBooking = false;
            DeactivatedAt = DateTime.UtcNow;
            DeactivationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            UpdatedAt = DateTime.UtcNow;

            AddDomainEvent(new EmployeeDeactivatedEvent(Id, BusinessId, GetFullName(), reason));
        }

        /// <summary>
        /// İşletme sahibinin kendi çalışan kaydını (işten ayrılmış olsa bile)
        /// yeniden aktifleştirmesini sağlar. Sahiplik uygulama katmanında
        /// doğrulanır; bu metot yalnızca sahip kaydı için çağrılmalıdır.
        /// Çalışma saati tanımlıysa randevu kabul edebilirlik geri açılır.
        /// </summary>
        public void ReactivateOwnerRecord()
        {
            if (IsActive && !DeactivatedAt.HasValue)
                return;

            IsActive = true;
            IsAvailableForBooking = _workingHours.Any(w => !w.IsDeleted);
            DeactivatedAt = null;
            DeactivationReason = null;
            UpdatedAt = DateTime.UtcNow;

            AddDomainEvent(new EmployeeActivatedEvent(Id, BusinessId, GetFullName()));
        }

        public void MakeAvailableForBooking()
        {
            if (!IsActive)
                throw new DomainException("Pasif çalışan randevu alamaz.");

            IsAvailableForBooking = true;
            UpdatedAt = DateTime.UtcNow;
        }

        public void MakeUnavailableForBooking()
        {
            IsAvailableForBooking = false;
            UpdatedAt = DateTime.UtcNow;
        }

        public void UpdateProfile(
            string firstName,
            string lastName,
            string? title,
            string? bio,
            string? profilePictureUrl)
        {
            SetFirstName(firstName);
            SetLastName(lastName);
            SetTitle(title);
            SetBio(bio);
            SetProfilePicture(profilePictureUrl);

            AddDomainEvent(new EmployeeUpdatedEvent(Id, BusinessId, GetFullName()));
        }

        // ===== USER ILISKISI =====

        public void LinkToUser(User user)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));

            UserId = user.Id;
            User = user;
            UpdatedAt = DateTime.UtcNow;
        }

        public void UnlinkFromUser()
        {
            UserId = null;
            User = null;
            UpdatedAt = DateTime.UtcNow;
        }

        public bool IsLinkedToUser(Guid userId)
        {
            return UserId.HasValue && UserId.Value == userId;
        }

        /// <summary>
        /// Çalışanın self-servis yetkilerini tek çağrıda günceller. Yalnızca
        /// işletme yöneticisi tarafından çağrılır; yetki kontrolü uygulama
        /// katmanında yapılır.
        /// </summary>
        public void UpdateAuthorization(
            bool canListEmployees,
            bool canManageOwnWorkingHours,
            bool canManageOwnTimeOffs,
            bool canManageOwnSpecialWorkingHours,
            bool specialWorkingHourApprovalRequired)
        {
            CanListEmployees = canListEmployees;
            CanManageOwnWorkingHours = canManageOwnWorkingHours;
            CanManageOwnTimeOffs = canManageOwnTimeOffs;
            CanManageOwnSpecialWorkingHours = canManageOwnSpecialWorkingHours;
            SpecialWorkingHourApprovalRequired = specialWorkingHourApprovalRequired;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Çalışanın bu kullanıcı hesabına bağlı olup olmadığı.</summary>
        public bool IsSelf(Guid? userId)
            => userId.HasValue && UserId.HasValue && UserId.Value == userId.Value;

        /// <summary>
        /// Yetki anahtarına karşılık gelen bayrağın değerini döndürür.
        /// Tanımsız anahtar için <see cref="DomainException"/> fırlatır.
        /// </summary>
        /// <param name="permission">Sorgulanan yetki.</param>
        /// <returns>Yetki verilmişse true.</returns>
        public bool HasPermission(EnumEmployeePermission permission)
        {
            return permission switch
            {
                EnumEmployeePermission.CanListEmployees => CanListEmployees,
                EnumEmployeePermission.CanCreateEmployee => CanCreateEmployee,
                EnumEmployeePermission.CanCreateEmployeeAccount => CanCreateEmployeeAccount,
                EnumEmployeePermission.CanEditAllWorkingHours => CanEditAllWorkingHours,
                EnumEmployeePermission.CanEditOwnWorkingHours => CanManageOwnWorkingHours,
                EnumEmployeePermission.CanAddLeaveForOthers => CanAddLeaveForOthers,
                EnumEmployeePermission.CanRequestOwnLeave => CanManageOwnTimeOffs,
                EnumEmployeePermission.CanEditOthersLeaves => CanEditOthersLeaves,
                EnumEmployeePermission.CanEditOwnLeaves => CanEditOwnLeaves,
                EnumEmployeePermission.CanEditOthersSpecialHours => CanEditOthersSpecialHours,
                EnumEmployeePermission.CanEditOwnSpecialHours => CanManageOwnSpecialWorkingHours,
                _ => throw new DomainException("Tanımsız çalışan yetkisi.")
            };
        }

        /// <summary>
        /// Tek bir yetkiyi verir veya iptal eder. Denetim kaydı ve kısmi
        /// güncelleme akışlarında kullanılır.
        /// </summary>
        /// <param name="permission">Değiştirilecek yetki.</param>
        /// <param name="value">true ise verilir, false ise iptal edilir.</param>
        public void SetPermission(EnumEmployeePermission permission, bool value)
        {
            switch (permission)
            {
                case EnumEmployeePermission.CanListEmployees:
                    CanListEmployees = value;
                    break;
                case EnumEmployeePermission.CanCreateEmployee:
                    CanCreateEmployee = value;
                    break;
                case EnumEmployeePermission.CanCreateEmployeeAccount:
                    CanCreateEmployeeAccount = value;
                    break;
                case EnumEmployeePermission.CanEditAllWorkingHours:
                    CanEditAllWorkingHours = value;
                    break;
                case EnumEmployeePermission.CanEditOwnWorkingHours:
                    CanManageOwnWorkingHours = value;
                    break;
                case EnumEmployeePermission.CanAddLeaveForOthers:
                    CanAddLeaveForOthers = value;
                    break;
                case EnumEmployeePermission.CanRequestOwnLeave:
                    CanManageOwnTimeOffs = value;
                    break;
                case EnumEmployeePermission.CanEditOthersLeaves:
                    CanEditOthersLeaves = value;
                    break;
                case EnumEmployeePermission.CanEditOwnLeaves:
                    CanEditOwnLeaves = value;
                    break;
                case EnumEmployeePermission.CanEditOthersSpecialHours:
                    CanEditOthersSpecialHours = value;
                    break;
                case EnumEmployeePermission.CanEditOwnSpecialHours:
                    CanManageOwnSpecialWorkingHours = value;
                    break;
                default:
                    throw new DomainException("Tanımsız çalışan yetkisi.");
            }

            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Tüm yetki bayraklarını ve onay şartlarını tek çağrıda ayarlar.
        /// Yetki kontrolü uygulama katmanında yapılır.
        /// </summary>
        public void SetPermissions(
            bool canListEmployees,
            bool canCreateEmployee,
            bool canCreateEmployeeAccount,
            bool canEditAllWorkingHours,
            bool canEditOwnWorkingHours,
            bool canAddLeaveForOthers,
            bool canRequestOwnLeave,
            bool canEditOthersLeaves,
            bool canEditOwnLeaves,
            bool canEditOthersSpecialHours,
            bool canEditOwnSpecialHours,
            bool requireApprovalForOwnLeave,
            bool requireApprovalForOwnSpecialHours)
        {
            CanListEmployees = canListEmployees;
            CanCreateEmployee = canCreateEmployee;
            CanCreateEmployeeAccount = canCreateEmployeeAccount;
            CanEditAllWorkingHours = canEditAllWorkingHours;
            CanManageOwnWorkingHours = canEditOwnWorkingHours;
            CanAddLeaveForOthers = canAddLeaveForOthers;
            // Iki yetki birbirinden bagimsizdir: talep olusturma ile mevcut
            // kayitlari duzenleme ayri ayri verilebilir.
            CanManageOwnTimeOffs = canRequestOwnLeave;
            CanEditOwnLeaves = canEditOwnLeaves;
            CanEditOthersLeaves = canEditOthersLeaves;
            CanEditOthersSpecialHours = canEditOthersSpecialHours;
            CanManageOwnSpecialWorkingHours = canEditOwnSpecialHours;
            RequireApprovalForOwnLeave = requireApprovalForOwnLeave;
            SpecialWorkingHourApprovalRequired = requireApprovalForOwnSpecialHours;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Yetki yoksa iş kuralı hatası fırlatır. Uygulama katmanındaki
        /// savunma-derinliği kontrollerinde kullanılır.
        /// </summary>
        /// <param name="permission">Gerekli yetki.</param>
        /// <exception cref="DomainException">Yetki verilmemişse.</exception>
        public void EnsurePermission(EnumEmployeePermission permission)
        {
            if (!HasPermission(permission))
                throw new DomainException("Employee.PermissionDenied");
        }

        /// <summary>
        /// Çalışanın kendi özel çalışma saati değişikliklerinde yönetici onayı
        /// gerekip gerekmediğini ayarlar. Yalnızca işletme yöneticisi çağırır.
        /// </summary>
        /// <param name="required">true ise kendi özel saatleri onaya düşer.</param>
        public void SetSpecialWorkingHourApprovalRequired(bool required)
        {
            SpecialWorkingHourApprovalRequired = required;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Çalışanın kendi izin taleplerinde yönetici onayı gerekip
        /// gerekmediğini ayarlar. Yalnızca işletme yöneticisi çağırır.
        /// </summary>
        /// <param name="required">true ise kendi izinleri onaya düşer.</param>
        public void SetOwnLeaveApprovalRequired(bool required)
        {
            RequireApprovalForOwnLeave = required;
            UpdatedAt = DateTime.UtcNow;
        }

        // ===== SERVICE METHODS =====

        public void AddService(EmployeeService employeeService)
        {
            if (employeeService == null)
                throw new ArgumentNullException(nameof(employeeService));

            if (employeeService.EmployeeId != Id)
                throw new DomainException("Hizmet bu çalışana ait değil.");

            if (_employeeServices.Any(es => es.ServiceId == employeeService.ServiceId && !es.IsDeleted))
                throw new DomainException("Bu hizmet zaten çalışana atanmış.");

            _employeeServices.Add(employeeService);
            UpdatedAt = DateTime.UtcNow;
        }

        public void RemoveService(EmployeeService employeeService)
        {
            if (employeeService == null)
                throw new ArgumentNullException(nameof(employeeService));

            if (!_employeeServices.Contains(employeeService))
                throw new DomainException("Bu hizmet çalışanda bulunamadı.");

            _employeeServices.Remove(employeeService);
            UpdatedAt = DateTime.UtcNow;
        }

        public bool CanProvideService(Guid serviceId)
        {
            return _employeeServices.Any(es => es.ServiceId == serviceId && !es.IsDeleted);
        }

        // ===== WORKING HOUR METHODS =====

        public void AddWorkingHour(EmployeeWorkingHour workingHour)
        {
            if (workingHour == null)
                throw new ArgumentNullException(nameof(workingHour));

            if (workingHour.EmployeeId != Id)
                throw new DomainException("Çalışma saati bu çalışana ait değil.");

            if (_workingHours.Any(w => w.DayOfWeek == workingHour.DayOfWeek && !w.IsDeleted))
                throw new DomainException($"{workingHour.DayOfWeek} günü için zaten çalışma saati tanımlı.");

            _workingHours.Add(workingHour);
            UpdatedAt = DateTime.UtcNow;
        }

        public void RemoveWorkingHour(EmployeeWorkingHour workingHour)
        {
            if (workingHour == null)
                throw new ArgumentNullException(nameof(workingHour));

            if (!_workingHours.Contains(workingHour))
                throw new DomainException("Bu çalışma saati çalışanda bulunamadı.");

            _workingHours.Remove(workingHour);
            UpdatedAt = DateTime.UtcNow;
        }

        public EmployeeWorkingHour? GetWorkingHourByDay(DayOfWeek day)
        {
            return _workingHours.FirstOrDefault(w => w.DayOfWeek == day && !w.IsDeleted);
        }

        public bool IsWorkingOn(DateTime dateTime)
        {
            var workingHour = GetWorkingHourByDay(dateTime.DayOfWeek);
            if (workingHour == null || workingHour.IsClosed)
                return false;

            // Mola ve onaylı izin kontrolleri aralık bazlı metodlarda yapılır.
            return workingHour.IsWithinWorkingHours(dateTime) &&
                   !workingHour.IsWithinBreakTime(dateTime);
        }

        /// <summary>
        /// Aralığın tamamının çalışanın mesai saatlerinde ve mola dışında öldüğünü kontrol eder.
        /// Onaylı izin kontrolü ayrı bir metottur (IsOnApprovedTimeOff).
        /// </summary>
        public bool IsWorkingDuring(DateTime start, DateTime end)
        {
            var workingHour = GetWorkingHourByDay(start.DayOfWeek);
            if (workingHour == null || workingHour.IsClosed)
                return false;

            return workingHour.IsWithinWorkingHours(start, end) &&
                   !workingHour.OverlapsBreak(start, end);
        }

        // ===== TIME OFF METHODS =====

        public void AddTimeOff(EmployeeTimeOff timeOff)
        {
            if (timeOff == null)
                throw new ArgumentNullException(nameof(timeOff));

            if (timeOff.EmployeeId != Id)
                throw new DomainException("İzin bu çalışana ait değil.");

            if (_timeOffs.Any(t => t.StartDate < timeOff.EndDate && t.EndDate > timeOff.StartDate && !t.IsDeleted))
                throw new DomainException("Bu tarih aralığında zaten izin var.");

            _timeOffs.Add(timeOff);
            UpdatedAt = DateTime.UtcNow;
        }

        public void RemoveTimeOff(EmployeeTimeOff timeOff)
        {
            if (timeOff == null)
                throw new ArgumentNullException(nameof(timeOff));

            if (!_timeOffs.Contains(timeOff))
                throw new DomainException("Bu izin çalışanda bulunamadı.");

            _timeOffs.Remove(timeOff);
            UpdatedAt = DateTime.UtcNow;
        }

        public bool IsOnTimeOff(DateTime dateTime)
        {
            // Onaylanmamış (bekleyen/reddedilmiş) izinler çalışanı mesaiten düşürmez.
            return _timeOffs.Any(t => t.IsApproved && !t.IsDeleted && t.IsDateWithinTimeOff(dateTime));
        }

        /// <summary>
        /// Onaylı ve silinmemiş izinlerin verilen aralıkla kesişip kesmediğini kontrol eder.
        /// Aralık yerel duvar saatinde verilir.
        /// </summary>
        public bool IsOnApprovedTimeOff(DateTime start, DateTime end)
        {
            return _timeOffs.Any(t => t.IsApproved && !t.IsDeleted && t.OverlapsWith(start, end));
        }

        // ===== HELPER METHODS =====

        public string GetFullName()
        {
            return $"{FirstName} {LastName}";
        }

        public string GetDisplayName()
        {
            if (!string.IsNullOrEmpty(Title))
                return $"{GetFullName()} - {Title}";

            return GetFullName();
        }
    }
}