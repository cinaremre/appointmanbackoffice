using Rezervise.Domain.Common;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Events.Business;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.ValueObjects;

namespace Rezervise.Domain.Entities
{
    public class Business : BaseEntity
    {
        public string? AppointmentPolicy { get; set; }
        public int? NoShowThreshold { get; set; }
        public bool AutoBlacklist { get; set; }
        public bool AutoOffer { get; set; }
        public string WaitlistPriority { get; set; } = "FIFO";
        public int MaxCandidates { get; set; } = 3;
        public int OfferTtlMinutes { get; set; } = 10;
        public decimal? SmsSpendLimit { get; set; }
        public decimal? WhatsAppSpendLimit { get; set; }
        public bool FreeChannelsFirst { get; set; }
        public bool SmsEnabled { get; set; }
        public bool WhatsAppEnabled { get; set; }
        public bool AutoCancelUnconfirmed { get; set; }
        public int? RebookWeeks { get; set; }
        public bool AutoRebook { get; set; }
        public bool DraftSaleOnCompletion { get; set; }
        public bool IsFeatured { get; set; }
        public DateTime? FeaturedUntil { get; set; }
        public string Name { get; private set; }

        /// <summary>
        /// İşletmenin benzersiz web adresi (ör. "deniz-erkek-kuaforu").
        /// Oluşturulurken otomatik üretilir; isim değişikliğinde değişmez.
        /// </summary>
        public string Slug { get; private set; }

        public string? Description { get; private set; }
        public EnumBusinessType BusinessType { get; private set; }
        public Address Address { get; private set; }
        public PhoneNumber PhoneNumber { get; private set; }
        public Email Email { get; private set; }
        public string? WebsiteUrl { get; private set; }
        public string? LogoUrl { get; private set; }
        public bool IsActive { get; private set; }
        public bool IsVerified { get; private set; }

        /// <summary>
        /// Backoffice onayı: mobil üzerinden yeni kaydolan işletmeler bu bayrak
        /// false ile başlar ve arama sonuçlarında görünmez; backoffice onayı
        /// sonrası true olur ve bildirim gönderilir.
        /// </summary>
        public bool IsApproved { get; private set; }

        /// <summary>Backoffice onayının verildiği an (UTC); onaylanmamışsa null.</summary>
        public DateTime? ApprovedAt { get; private set; }

        /// <summary>
        /// Kapatma talebi: işletme sahibinin kapatma isteği backoffice onayına
        /// düşer. Talep onaylanana kadar işletme çalışmaya devam eder.
        /// </summary>
        public bool IsClosureRequested { get; private set; }

        /// <summary>Kapatma talebinin oluşturulduğu an (UTC).</summary>
        public DateTime? ClosureRequestedAt { get; private set; }

        /// <summary>Kapatma talebinde belirtilen gerekçe.</summary>
        public string? ClosureRequestReason { get; private set; }

        /// <summary>İşletmenin kapatıldığı an (UTC); kapatılmamışsa null.</summary>
        public DateTime? ClosedAt { get; private set; }

        public decimal? Rating { get; private set; }
        public int TotalReviews { get; private set; }
        public Guid OwnerId { get; private set; }

        /// <summary>
        /// Randevular arasında bırakılması gereken tampon süre (dakika).
        /// Müsaitlik hesabında mevcut randevunun bitişine eklenir; böylece
        /// iki randevu arasında en az bu kadar boşluk kalır.
        /// </summary>
        public int AppointmentBufferMinutes { get; private set; }

        public Guid? CategoryId { get; private set; }
        public BusinessCategory? Category { get; private set; }

        public User Owner { get; private set; }

        private readonly List<Service> _services = new();
        public IReadOnlyCollection<Service> Services => _services.AsReadOnly();

        private readonly List<WorkingHour> _workingHours = new();
        public IReadOnlyCollection<WorkingHour> WorkingHours => _workingHours.AsReadOnly();

        private readonly List<BusinessSpecialClosure> _specialClosures = new();
        public IReadOnlyCollection<BusinessSpecialClosure> SpecialClosures => _specialClosures.AsReadOnly();

        private readonly List<Appointment> _appointments = new();
        public IReadOnlyCollection<Appointment> Appointments => _appointments.AsReadOnly();

        private readonly List<Favorite> _favorites = new();
        public IReadOnlyCollection<Favorite> Favorites => _favorites.AsReadOnly();

        private readonly List<Review> _reviews = new();
        public IReadOnlyCollection<Review> Reviews => _reviews.AsReadOnly();

        private readonly List<Employee> _employees = new();
        public IReadOnlyCollection<Employee> Employees => _employees.AsReadOnly();

        private readonly List<BusinessServiceCategory> _serviceCategories = new();
        public IReadOnlyCollection<BusinessServiceCategory> ServiceCategories => _serviceCategories.AsReadOnly();

        private readonly List<BlacklistEntry> _blacklistEntries = new();
        public IReadOnlyCollection<BlacklistEntry> BlacklistEntries => _blacklistEntries.AsReadOnly();

        private Business() { }

        public Business(string name, EnumBusinessType businessType, Address address,
                PhoneNumber phoneNumber, Email email, Guid ownerId)
            : this(Guid.NewGuid(), name, businessType, address, phoneNumber, email, ownerId)
        {
        }

        public Business(Guid id, string name, EnumBusinessType businessType, Address address,
               PhoneNumber phoneNumber, Email email, Guid ownerId)
            : base(id)
        {
            SetName(name);
            Slug = BusinessSlug.Normalize(name);
            BusinessType = businessType;
            Address = address ?? throw new ArgumentNullException(nameof(address));
            PhoneNumber = phoneNumber ?? throw new ArgumentNullException(nameof(phoneNumber));
            Email = email ?? throw new ArgumentNullException(nameof(email));
            OwnerId = ownerId;
            IsActive = true;
            IsVerified = false;
            IsApproved = false;
            ApprovedAt = null;
            IsClosureRequested = false;
            ClosureRequestedAt = null;
            ClosureRequestReason = null;
            ClosedAt = null;
            Rating = 0;
            TotalReviews = 0;
            AppointmentBufferMinutes = 0;

            AddDomainEvent(new BusinessCreatedEvent(Id, Name, OwnerId, BusinessType, email, Address, PhoneNumber, Email));
        }

        public void SetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new DomainException("İşletme adı boş olamaz.");

            if (name.Length < 2 || name.Length > 100)
                throw new DomainException("İşletme adı 2-100 karakter arasında olmalıdır.");

            var oldName = Name;
            Name = name;
            UpdatedAt = DateTime.UtcNow;

            if (!string.IsNullOrEmpty(oldName) && oldName != name)
            {
                var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
                updatedEvent.AddChange("Name", oldName, name);
                AddDomainEvent(updatedEvent);
            }
        }

        /// <summary>
        /// İşletme oluşturulurken benzersizleştirilmiş slug'ı atar. İsim
        /// değişikliği (<see cref="SetName"/>) slug'ı değiştirmez; paylaşılmış
        /// bağlantıların korunması için bu metot yalnızca oluşturma / veri
        /// taşıma sırasında kullanılır.
        /// </summary>
        public void SetSlug(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                throw new DomainException("İşletme web adresi boş olamaz.");

            var normalized = slug.Trim().ToLowerInvariant();

            if (normalized.Length > BusinessSlug.MaxLength)
                throw new DomainException($"İşletme web adresi en fazla {BusinessSlug.MaxLength} karakter olabilir.");

            foreach (var ch in normalized)
            {
                if (!(ch is >= 'a' and <= 'z' || ch is >= '0' and <= '9' || ch == '-'))
                    throw new DomainException("İşletme web adresi yalnızca küçük harf, rakam ve tire içerebilir.");
            }

            if (normalized.StartsWith('-') || normalized.EndsWith('-') || normalized.Contains("--"))
                throw new DomainException("İşletme web adresi geçersiz tire kullanımı içeriyor.");

            Slug = normalized;
            UpdatedAt = DateTime.UtcNow;
        }

        public void SetDescription(string? description)
        {
            if (description != null && description.Length > 500)
                throw new DomainException("Açiklama 500 karakterden uzun olamaz.");

            var oldDescription = Description;
            Description = description;
            UpdatedAt = DateTime.UtcNow;

            if (oldDescription != description)
            {
                var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
                updatedEvent.AddChange("Description", oldDescription ?? string.Empty, description ?? string.Empty);
                AddDomainEvent(updatedEvent);
            }
        }

        public void SetCategory(BusinessCategory? category)
        {
            var oldCategoryId = CategoryId;
            Category = category;
            CategoryId = category?.Id;
            UpdatedAt = DateTime.UtcNow;

            if (oldCategoryId != CategoryId)
            {
                var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
                updatedEvent.AddChange("CategoryId", oldCategoryId?.ToString() ?? "null", CategoryId?.ToString() ?? "null");
                AddDomainEvent(updatedEvent);
            }
        }

        public void UpdateContactInfo(PhoneNumber phoneNumber, Email email, string? websiteUrl)
        {
            var oldPhoneNumber = PhoneNumber;
            var oldEmail = Email;
            var oldWebsiteUrl = WebsiteUrl;

            PhoneNumber = phoneNumber ?? throw new ArgumentNullException(nameof(phoneNumber));
            Email = email ?? throw new ArgumentNullException(nameof(email));
            WebsiteUrl = websiteUrl;
            UpdatedAt = DateTime.UtcNow;

            var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
            if (oldPhoneNumber != phoneNumber)
                updatedEvent.AddChange("PhoneNumber", oldPhoneNumber, phoneNumber);
            if (oldEmail != email)
                updatedEvent.AddChange("Email", oldEmail, email);
            if (oldWebsiteUrl != websiteUrl)
                updatedEvent.AddChange("WebsiteUrl", oldWebsiteUrl ?? string.Empty, websiteUrl ?? string.Empty);

            if (updatedEvent.Changes.Any())
                AddDomainEvent(updatedEvent);
        }

        public void UpdateAddress(Address address)
        {
            if (address == null)
                throw new ArgumentNullException(nameof(address));

            var oldAddress = Address;
            Address = address;
            UpdatedAt = DateTime.UtcNow;

            if (oldAddress != address)
            {
                var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
                updatedEvent.AddChange(
                    "Address",
                    $"CityId: {oldAddress?.CityId}, DistrictId: {oldAddress?.DistrictId}",
                    $"CityId: {address.CityId}, DistrictId: {address.DistrictId}");
                AddDomainEvent(updatedEvent);
            }
        }

        public void UpdateLogo(string? logoUrl)
        {
            var oldLogoUrl = LogoUrl;
            LogoUrl = logoUrl;
            UpdatedAt = DateTime.UtcNow;

            if (oldLogoUrl != logoUrl)
            {
                var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
                updatedEvent.AddChange("LogoUrl", oldLogoUrl ?? string.Empty, logoUrl ?? string.Empty);
                AddDomainEvent(updatedEvent);
            }
        }

        public void Activate(string? activatedBy = null)
        {
            if (IsActive)
                return;

            IsActive = true;
            ClosedAt = null;
            UpdatedAt = DateTime.UtcNow;
            AddDomainEvent(new BusinessActivatedEvent(Id, Name, OwnerId, BusinessType, activatedBy));
        }

        public void Deactivate(string? deactivatedBy = null, string? reason = null)
        {
            if (!IsActive)
                return;

            IsActive = false;
            ClearClosureRequest();
            UpdatedAt = DateTime.UtcNow;
            AddDomainEvent(new BusinessDeactivatedEvent(Id, Name, OwnerId, BusinessType, deactivatedBy, reason));
        }

        public void Verify(string? verifiedBy = null)
        {
            if (IsVerified)
                return;

            IsVerified = true;
            UpdatedAt = DateTime.UtcNow;
            AddDomainEvent(new BusinessVerifiedEvent(Id, Name, OwnerId, BusinessType, verifiedBy));
        }

        /// <summary>
        /// Backoffice onayı: işletmeyi onaylar. Bildirim (owner'a
        /// "hoşgeldiniz" mesajı) uygulama katmanında bu metoddan sonra
        /// oluşturulur. Zaten onaylıysa idempotenttir.
        /// </summary>
        public void Approve()
        {
            if (IsApproved)
                return;

            IsApproved = true;
            ApprovedAt = DateTime.UtcNow;
            UpdatedAt = DateTime.UtcNow;
        }

        public void ChangeOwner(Guid newOwnerId, string? changedBy = null)
        {
            if (newOwnerId == Guid.Empty)
                throw new ArgumentException("Yeni sahip ID boş olamaz.", nameof(newOwnerId));

            if (OwnerId == newOwnerId)
                throw new DomainException("İşletme zaten bu kullanıcıya ait.");

            var oldOwnerId = OwnerId;
            OwnerId = newOwnerId;
            UpdatedAt = DateTime.UtcNow;

            AddDomainEvent(new BusinessOwnerChangedEvent(Id, Name, oldOwnerId, newOwnerId, BusinessType, changedBy));
        }

        public void UpdateBusinessType(EnumBusinessType newBusinessType, string? changedBy = null)
        {
            if (BusinessType == newBusinessType)
                return;

            var oldBusinessType = BusinessType;
            BusinessType = newBusinessType;
            UpdatedAt = DateTime.UtcNow;

            AddDomainEvent(new BusinessCategoryChangedEvent(Id, Name, OwnerId, oldBusinessType, newBusinessType, changedBy));
        }

        public void Suspend(string? suspendedBy = null, string? reason = null, DateTime? suspendedUntil = null)
        {
            if (!IsActive)
                return;

            IsActive = false;
            ClearClosureRequest();
            UpdatedAt = DateTime.UtcNow;
            AddDomainEvent(new BusinessSuspendedEvent(Id, Name, OwnerId, BusinessType, suspendedBy, reason, suspendedUntil));
        }

        public void Close(string? closedBy = null, string? reason = null)
        {
            if (!IsActive)
                return;

            IsActive = false;
            ClearClosureRequest();
            ClosedAt = DateTime.UtcNow;
            UpdatedAt = DateTime.UtcNow;
            AddDomainEvent(new BusinessClosedEvent(Id, Name, OwnerId, BusinessType, closedBy, reason));
        }

        /// <summary>
        /// İşletme sahibinin kapatma talebini oluşturur. İşletme onaylı ve aktif
        /// olmalıdır; talep backoffice onayına düşer ve onaylanana kadar işletme
        /// çalışmaya devam eder. Aynı talep tekrar gönderilirse idempotenttir.
        /// </summary>
        public void RequestClosure(string? requestedBy = null, string? reason = null)
        {
            if (!IsApproved)
                throw new DomainException("Onaylanmamış işletme için kapatma talebi oluşturulamaz.");

            if (!IsActive)
                throw new DomainException("İşletme zaten kapalı.");

            if (IsClosureRequested)
                return;

            IsClosureRequested = true;
            ClosureRequestedAt = DateTime.UtcNow;
            ClosureRequestReason = reason;
            UpdatedAt = DateTime.UtcNow;

            AddDomainEvent(new BusinessClosureRequestedEvent(
                Id, Name, OwnerId, BusinessType, requestedBy, reason));
        }

        /// <summary>
        /// Onay bekleyen kapatma talebinden vazgeçer. İşletme açık kalır;
        /// bekleyen talep yoksa idempotenttir.
        /// </summary>
        public void CancelClosureRequest(string? cancelledBy = null)
        {
            if (!IsClosureRequested)
                return;

            ClearClosureRequest();
            UpdatedAt = DateTime.UtcNow;

            AddDomainEvent(new BusinessClosureRequestCancelledEvent(
                Id, Name, OwnerId, BusinessType, cancelledBy));
        }

        /// <summary>
        /// Backoffice onayı: bekleyen kapatma talebini sonuçlandırır ve işletmeyi
        /// kapatır. Bekleyen talep yoksa hata döner.
        /// </summary>
        public void ApproveClosure(string? approvedBy = null, string? reason = null)
        {
            if (!IsClosureRequested)
                throw new DomainException("Bekleyen kapatma talebi yok.");

            ClearClosureRequest();
            Close(approvedBy, string.IsNullOrWhiteSpace(reason) ? "Kapatma talebi onaylandı" : reason);
        }

        /// <summary>
        /// Bekleyen kapatma talebi alanlarını temizler. İşletme kapanınca/askıya
        /// alınınca talebin havada kalmaması için kullanılır.
        /// </summary>
        private void ClearClosureRequest()
        {
            IsClosureRequested = false;
            ClosureRequestedAt = null;
            ClosureRequestReason = null;
        }

        // ============= BLACKLIST METHODS =============

        public void AddBlacklistEntry(BlacklistEntry entry)
        {
            if (entry == null)
                throw new ArgumentNullException(nameof(entry));

            if (entry.BusinessId != Id)
                throw new DomainException("Kara liste kaydı bu işletmeye ait değil.");

            if (_blacklistEntries.Any(b => b.UserId == entry.UserId && !b.IsDeleted))
                throw new DomainException("Bu kullanıcı zaten kara listede.");

            _blacklistEntries.Add(entry);
            UpdatedAt = DateTime.UtcNow;
        }

        public bool IsUserBlacklisted(Guid userId)
        {
            return _blacklistEntries.Any(b => b.UserId == userId && !b.IsDeleted);
        }

        public BlacklistEntry? GetActiveBlacklistEntry(Guid userId)
        {
            return _blacklistEntries.FirstOrDefault(b => b.UserId == userId && !b.IsDeleted);
        }

        public IReadOnlyCollection<BlacklistEntry> GetActiveBlacklistEntries()
        {
            return _blacklistEntries
                .Where(b => !b.IsDeleted)
                .OrderByDescending(b => b.BlacklistedAt)
                .ToList()
                .AsReadOnly();
        }

        // ============= SERVICE CATEGORY METHODS =============

        public void AddServiceCategory(ServiceCategory serviceCategory)
        {
            if (serviceCategory == null)
                throw new ArgumentNullException(nameof(serviceCategory));

            if (!serviceCategory.IsRoot())
                throw new DomainException("İşletmeye sadece root kategori eklenebilir.");

            if (_serviceCategories.Any(sc => sc.ServiceCategoryId == serviceCategory.Id && !sc.IsDeleted))
                throw new DomainException("Bu kategori zaten işletmeye eklenmiş.");

            var businessServiceCategory = new BusinessServiceCategory(Id, serviceCategory.Id);
            _serviceCategories.Add(businessServiceCategory);
            UpdatedAt = DateTime.UtcNow;
        }

        public void RemoveServiceCategory(ServiceCategory serviceCategory)
        {
            if (serviceCategory == null)
                throw new ArgumentNullException(nameof(serviceCategory));

            var businessServiceCategory = _serviceCategories
                .FirstOrDefault(sc => sc.ServiceCategoryId == serviceCategory.Id && !sc.IsDeleted);

            if (businessServiceCategory is null)
                throw new DomainException("Bu kategori işletmede bulunamadı.");

            _serviceCategories.Remove(businessServiceCategory);
            UpdatedAt = DateTime.UtcNow;
        }

        public bool HasServiceCategory(Guid serviceCategoryId)
        {
            return _serviceCategories.Any(sc => sc.ServiceCategoryId == serviceCategoryId && !sc.IsDeleted);
        }

        public bool CanProvideServiceCategory(Guid serviceCategoryRootId)
        {
            return _serviceCategories.Any(sc => sc.ServiceCategoryId == serviceCategoryRootId && !sc.IsDeleted);
        }

        // ============= EMPLOYEE METHODS =============

        public void AddEmployee(Employee employee)
        {
            if (employee == null)
                throw new ArgumentNullException(nameof(employee));

            if (employee.BusinessId != Id)
                throw new DomainException("Çalisan bu işletmeye ait değil.");

            if (_employees.Any(e => e.GetFullName() == employee.GetFullName() && !e.IsDeleted))
                throw new DomainException("Bu isimde bir çalisan zaten mevcut.");

            _employees.Add(employee);
            UpdatedAt = DateTime.UtcNow;
        }

        public void RemoveEmployee(Employee employee)
        {
            if (employee == null)
                throw new ArgumentNullException(nameof(employee));

            if (!_employees.Contains(employee))
                throw new DomainException("Bu çalisan işletmede bulunamadı.");

            _employees.Remove(employee);
            UpdatedAt = DateTime.UtcNow;
        }

        public Employee? GetEmployeeById(Guid employeeId)
        {
            return _employees.FirstOrDefault(e => e.Id == employeeId && !e.IsDeleted);
        }

        public IReadOnlyCollection<Employee> GetActiveEmployees()
        {
            return _employees
                .Where(e => e.IsActive && !e.IsDeleted)
                .OrderBy(e => e.DisplayOrder)
                .ToList()
                .AsReadOnly();
        }

        public IReadOnlyCollection<Employee> GetAvailableEmployeesForService(Guid serviceId)
        {
            return _employees
                .Where(e => e.IsActive &&
                            e.IsAvailableForBooking &&
                            e.CanProvideService(serviceId) &&
                            !e.IsDeleted)
                .OrderBy(e => e.DisplayOrder)
                .ToList()
                .AsReadOnly();
        }

        // ============= SERVICE METHODS =============

        public void AddService(Service service)
        {
            if (service == null)
                throw new ArgumentNullException(nameof(service));

            if (service.BusinessId != Id)
                throw new DomainException("Hizmet bu işletmeye ait değil.");

            if (_services.Any(s => s.Name == service.Name && !s.IsDeleted))
                throw new DomainException("Bu isimde bir hizmet zaten mevcut.");

            var serviceCategoryRoot = service.ServiceCategory?.GetRootCategory();
            if (serviceCategoryRoot != null && !HasServiceCategory(serviceCategoryRoot.Id))
                throw new DomainException("Hizmetin kategorisi işletmeye ekli değil.");

            _services.Add(service);
            UpdatedAt = DateTime.UtcNow;

            var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
            updatedEvent.AddChange("ServiceAdded", service.Name, $"Hizmet eklendi: {service.Name}");
            AddDomainEvent(updatedEvent);
        }

        public void RemoveService(Service service)
        {
            if (service == null)
                throw new ArgumentNullException(nameof(service));

            if (!_services.Contains(service))
                throw new DomainException("Bu hizmet işletmede bulunamadı.");

            _services.Remove(service);
            UpdatedAt = DateTime.UtcNow;

            var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
            updatedEvent.AddChange("ServiceRemoved", service.Name, $"Hizmet silindi: {service.Name}");
            AddDomainEvent(updatedEvent);
        }

        public Service? GetServiceById(Guid serviceId)
        {
            return _services.FirstOrDefault(s => s.Id == serviceId && !s.IsDeleted);
        }

        public IReadOnlyCollection<Service> GetActiveServices()
        {
            return _services.Where(s => s.IsActive && !s.IsDeleted).ToList().AsReadOnly();
        }

        // ============= WORKING HOUR METHODS =============

        public void AddWorkingHour(WorkingHour workingHour)
        {
            if (workingHour == null)
                throw new ArgumentNullException(nameof(workingHour));

            if (workingHour.BusinessId != Id)
                throw new DomainException("Çalisma saati bu işletmeye ait değil.");

            if (_workingHours.Any(w => w.DayOfWeek == workingHour.DayOfWeek && !w.IsDeleted))
                throw new DomainException($"{workingHour.DayOfWeek} günü için zaten çalisma saati tanımlı.");

            _workingHours.Add(workingHour);
            UpdatedAt = DateTime.UtcNow;

            var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
            updatedEvent.AddChange("WorkingHourAdded", workingHour.DayOfWeek, $"{workingHour.DayOfWeek}: {workingHour.StartTime}-{workingHour.EndTime}");
            AddDomainEvent(updatedEvent);
        }

        public void RemoveWorkingHour(WorkingHour workingHour)
        {
            if (workingHour == null)
                throw new ArgumentNullException(nameof(workingHour));

            if (!_workingHours.Contains(workingHour))
                throw new DomainException("Bu çalisma saati işletmede bulunamadı.");

            _workingHours.Remove(workingHour);
            UpdatedAt = DateTime.UtcNow;

            var updatedEvent = new BusinessUpdatedEvent(Id, Name, OwnerId, BusinessType);
            updatedEvent.AddChange("WorkingHourRemoved", workingHour.DayOfWeek, $"{workingHour.DayOfWeek} çalisma saati silindi");
            AddDomainEvent(updatedEvent);
        }

        public WorkingHour? GetWorkingHourByDay(DayOfWeek day)
        {
            return _workingHours.FirstOrDefault(w => w.DayOfWeek == day && !w.IsDeleted);
        }

        public bool IsOpenOn(DateTime dateTime)
        {
            var workingHour = GetWorkingHourByDay(dateTime.DayOfWeek);
            if (workingHour == null || workingHour.IsClosed)
                return false;

            return workingHour.IsWithinWorkingHours(dateTime);
        }

        /// <summary>
        /// Aralığın tamamının o günün mesai saatleri içinde kaldığını kontrol eder.
        /// Nokta kontrolü yerine kullanılır; aralık yerel duvar saatinde verilir.
        /// </summary>
        public bool IsOpenDuring(DateTime start, DateTime end)
        {
            var workingHour = GetWorkingHourByDay(start.DayOfWeek);
            if (workingHour == null || workingHour.IsClosed)
                return false;

            return workingHour.IsWithinWorkingHours(start, end);
        }

        /// <summary>
        /// Randevular arası tampon süreyi ayarlar. Negatif olamaz; aşırı
        /// büyük değerler müsaitliği tamamen kapatacağından üst sınır uygulanır.
        /// </summary>
        public void SetAppointmentBufferMinutes(int minutes)
        {
            if (minutes < 0)
                throw new DomainException("Randevu tampon süresi negatif olamaz.");

            if (minutes > 240)
                throw new DomainException("Randevu tampon süresi 240 dakikadan fazla olamaz.");

            AppointmentBufferMinutes = minutes;
            UpdatedAt = DateTime.UtcNow;
        }

        // ============= SPECIAL CLOSURE METHODS =============

        public void AddSpecialClosure(BusinessSpecialClosure closure)
        {
            if (closure == null)
                throw new ArgumentNullException(nameof(closure));

            if (closure.BusinessId != Id)
                throw new DomainException("Kapanış bu işletmeye ait değil.");

            _specialClosures.Add(closure);
            UpdatedAt = DateTime.UtcNow;
        }

        public void RemoveSpecialClosure(BusinessSpecialClosure closure)
        {
            if (closure == null)
                throw new ArgumentNullException(nameof(closure));

            if (!_specialClosures.Contains(closure))
                throw new DomainException("Bu kapanış işletmede bulunamadı.");

            _specialClosures.Remove(closure);
            UpdatedAt = DateTime.UtcNow;
        }

        public IReadOnlyCollection<BusinessSpecialClosure> GetActiveSpecialClosures()
        {
            return _specialClosures
                .Where(c => !c.IsDeleted)
                .OrderBy(c => c.StartDate)
                .ToList()
                .AsReadOnly();
        }

        /// <summary>
        /// Verilen yerel zaman aralığında işletmeyi kapatan özel kapanış var mı?
        /// </summary>
        public bool IsClosedBySpecialClosure(DateTime localStart, DateTime localEnd)
        {
            return _specialClosures.Any(c => !c.IsDeleted && c.OverlapsWith(localStart, localEnd));
        }

        /// <summary>
        /// Verilen yerel günün tamamını kapatan bir özel kapanış var mı?
        /// Slot üretimini erkenden durdurmak için kullanılır.
        /// </summary>
        public bool IsFullyClosedOn(DateTime localDate)
        {
            var date = localDate.Date;
            return _specialClosures.Any(c =>
                !c.IsDeleted &&
                c.IsFullDay &&
                c.CoversDate(date));
        }

        // ============= RATING METHODS =============

        public void UpdateRating(decimal newRating)
        {
            if (newRating < 0 || newRating > 5)
                throw new DomainException("Puan 0-5 arasında olmalıdır.");

            var oldRating = Rating ?? 0;
            Rating = Math.Round(newRating, 1);
            UpdatedAt = DateTime.UtcNow;

            if (oldRating != Rating)
            {
                AddDomainEvent(new BusinessRatingUpdatedEvent(Id, Name, OwnerId, BusinessType, oldRating, Rating.Value));
            }
        }

        public void IncrementTotalReviews()
        {
            TotalReviews++;
            UpdatedAt = DateTime.UtcNow;
        }

        public void DecrementTotalReviews()
        {
            if (TotalReviews > 0)
            {
                TotalReviews--;
                UpdatedAt = DateTime.UtcNow;
            }
        }

        // ============= FAVORITE METHODS =============

        public int GetFavoriteCount()
        {
            return _favorites.Count;
        }

        public bool IsFavoritedBy(Guid userId)
        {
            return _favorites.Any(f => f.UserId == userId && !f.IsDeleted);
        }

        public void AddFavorite(Favorite favorite)
        {
            if (favorite == null)
                throw new ArgumentNullException(nameof(favorite));

            if (favorite.BusinessId != Id)
                throw new DomainException("Favori bu işletmeye ait değil.");

            if (_favorites.Any(f => f.UserId == favorite.UserId && !f.IsDeleted))
                throw new DomainException("Bu işletme zaten favorilerde.");

            _favorites.Add(favorite);
            UpdatedAt = DateTime.UtcNow;

            AddDomainEvent(new BusinessFavoriteAddedEvent(Id, Name, OwnerId, BusinessType, favorite.UserId));
        }

        public void RemoveFavorite(Favorite favorite)
        {
            if (favorite == null)
                throw new ArgumentNullException(nameof(favorite));

            if (!_favorites.Contains(favorite))
                throw new DomainException("Bu favori bulunamadı.");

            _favorites.Remove(favorite);
            UpdatedAt = DateTime.UtcNow;
        }

        // ============= APPOINTMENT METHODS =============

        public void AddAppointment(Appointment appointment)
        {
            if (appointment == null)
                throw new ArgumentNullException(nameof(appointment));

            if (appointment.BusinessId != Id)
                throw new DomainException("Randevu bu işletmeye ait değil.");

            _appointments.Add(appointment);
            UpdatedAt = DateTime.UtcNow;
        }

        public IReadOnlyCollection<Appointment> GetUpcomingAppointments()
        {
            return _appointments
                .Where(a => a.AppointmentDate > DateTime.UtcNow &&
                           a.Status == EnumAppointmentStatus.Confirmed &&
                           !a.IsDeleted)
                .OrderBy(a => a.AppointmentDate)
                .ToList()
                .AsReadOnly();
        }

        // ============= REVIEW METHODS =============

        public void AddReview(Review review)
        {
            if (review == null)
                throw new ArgumentNullException(nameof(review));

            if (review.BusinessId != Id)
                throw new DomainException("Yorum bu işletmeye ait değil.");

            IncrementTotalReviews();
            AddDomainEvent(new BusinessReviewReceivedEvent(
                Id, Name, OwnerId, BusinessType,
                review.Id, review.Rating, review.Comment, review.UserId));
        }
    }
}