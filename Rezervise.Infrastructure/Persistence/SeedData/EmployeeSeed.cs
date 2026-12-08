using Rezervise.Domain.Entities;
using Rezervise.Domain.ValueObjects;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    public static class EmployeeSeed
    {
        public static readonly Guid Emp1Id = Guid.Parse("c1000001-0000-0000-0000-000000000001");
        public static readonly Guid Emp2Id = Guid.Parse("c1000002-0000-0000-0000-000000000002");
        public static readonly Guid Emp3Id = Guid.Parse("c1000003-0000-0000-0000-000000000003");
        public static readonly Guid Emp4Id = Guid.Parse("c1000004-0000-0000-0000-000000000004");
        public static readonly Guid Emp5Id = Guid.Parse("c1000005-0000-0000-0000-000000000005");
        public static readonly Guid Emp6Id = Guid.Parse("c1000006-0000-0000-0000-000000000006");
        public static readonly Guid Emp7Id = Guid.Parse("c1000007-0000-0000-0000-000000000007");
        public static readonly Guid Emp8Id = Guid.Parse("c1000008-0000-0000-0000-000000000008");
        public static readonly Guid Emp9Id = Guid.Parse("c1000009-0000-0000-0000-000000000009");
        public static readonly Guid Emp10Id = Guid.Parse("c1000010-0000-0000-0000-000000000010");
        public static readonly Guid Emp11Id = Guid.Parse("c1000011-0000-0000-0000-000000000011");
        public static readonly Guid Emp12Id = Guid.Parse("c1000012-0000-0000-0000-000000000012");
        public static readonly Guid Emp13Id = Guid.Parse("c1000013-0000-0000-0000-000000000013");

        /// <summary>
        /// Yetkilendirme modülü seed personası. Tüm self-servis yetki bayraklarını
        /// ve onay şartlarını tek bir matriste toplar. <see cref="AuthorizationScenarios"/>
        /// bu personayı hesabı olan çalışanlara bağlar; unit testler matrisin ürün
        /// gereksinimleriyle uyumunu doğrular (EmployeeAuthorizationSeedTests).
        /// </summary>
        public sealed record EmployeeAuthorizationScenario(
            string Persona,
            bool CanListEmployees,
            bool CanCreateEmployee,
            bool CanCreateEmployeeAccount,
            bool CanEditAllWorkingHours,
            bool CanEditOwnWorkingHours,
            bool CanAddLeaveForOthers,
            bool CanRequestOwnLeave,
            bool CanEditOthersLeaves,
            bool CanEditOwnLeaves,
            bool CanEditOthersSpecialHours,
            bool CanEditOwnSpecialHours,
            bool RequireApprovalForOwnLeave,
            bool RequireApprovalForOwnSpecialHours)
        {
            /// <summary>Personayı verilen çalışanın yetki bayraklarına uygular.</summary>
            public void ApplyTo(Employee employee)
            {
                employee.SetPermissions(
                    canListEmployees: CanListEmployees,
                    canCreateEmployee: CanCreateEmployee,
                    canCreateEmployeeAccount: CanCreateEmployeeAccount,
                    canEditAllWorkingHours: CanEditAllWorkingHours,
                    canEditOwnWorkingHours: CanEditOwnWorkingHours,
                    canAddLeaveForOthers: CanAddLeaveForOthers,
                    canRequestOwnLeave: CanRequestOwnLeave,
                    canEditOthersLeaves: CanEditOthersLeaves,
                    canEditOwnLeaves: CanEditOwnLeaves,
                    canEditOthersSpecialHours: CanEditOthersSpecialHours,
                    canEditOwnSpecialHours: CanEditOwnSpecialHours,
                    requireApprovalForOwnLeave: RequireApprovalForOwnLeave,
                    requireApprovalForOwnSpecialHours: RequireApprovalForOwnSpecialHours);
            }
        }

        /// <summary>
        /// Hasan: tam yetkili. Tüm self-servis işlemleri onay beklemeden yapar
        /// (ücretli hesap ve geniş yetki matrisi senaryosu).
        /// </summary>
        public static readonly EmployeeAuthorizationScenario FullManager = new(
            Persona: "Tam yetkili çalışan (Hasan)",
            CanListEmployees: true,
            CanCreateEmployee: true,
            CanCreateEmployeeAccount: true,
            CanEditAllWorkingHours: true,
            CanEditOwnWorkingHours: true,
            CanAddLeaveForOthers: true,
            CanRequestOwnLeave: true,
            CanEditOthersLeaves: true,
            CanEditOwnLeaves: true,
            CanEditOthersSpecialHours: true,
            CanEditOwnSpecialHours: true,
            RequireApprovalForOwnLeave: false,
            RequireApprovalForOwnSpecialHours: false);

        /// <summary>
        /// Selin: kısıtlı. Listeleme ve kendi kayıtlarını yönetme yetkisi var;
        /// başkalarının kayıtlarına dokunamaz ve kendi izin/özel saat
        /// değişiklikleri yönetici onayına düşer.
        /// </summary>
        public static readonly EmployeeAuthorizationScenario RestrictedEmployee = new(
            Persona: "Kısıtlı çalışan (Selin)",
            CanListEmployees: true,
            CanCreateEmployee: false,
            CanCreateEmployeeAccount: false,
            CanEditAllWorkingHours: false,
            CanEditOwnWorkingHours: true,
            CanAddLeaveForOthers: false,
            CanRequestOwnLeave: true,
            CanEditOthersLeaves: false,
            CanEditOwnLeaves: true,
            CanEditOthersSpecialHours: false,
            CanEditOwnSpecialHours: true,
            RequireApprovalForOwnLeave: true,
            RequireApprovalForOwnSpecialHours: true);

        /// <summary>
        /// Kaan: minimal. Yalnızca kendi izin talebini oluşturabilir; hiçbir
        /// düzenleme yetkisi yoktur ve tüm talepleri onaya düşer.
        /// </summary>
        public static readonly EmployeeAuthorizationScenario MinimalEmployee = new(
            Persona: "Minimal çalışan (Kaan)",
            CanListEmployees: false,
            CanCreateEmployee: false,
            CanCreateEmployeeAccount: false,
            CanEditAllWorkingHours: false,
            CanEditOwnWorkingHours: false,
            CanAddLeaveForOthers: false,
            CanRequestOwnLeave: true,
            CanEditOthersLeaves: false,
            CanEditOwnLeaves: false,
            CanEditOthersSpecialHours: false,
            CanEditOwnSpecialHours: false,
            RequireApprovalForOwnLeave: true,
            RequireApprovalForOwnSpecialHours: true);

        /// <summary>
        /// Hesabı olan çalışanlar ve bu çalışanlara uygulanan yetki personası.
        /// Yalnızca giriş hesabı bulunan çalışanlar bağlanır; diğer çalışanlar
        /// varsayılan (tümü kapalı, onay şartları açık) durumda kalır.
        /// </summary>
        public static readonly IReadOnlyDictionary<Guid, EmployeeAuthorizationScenario> AuthorizationScenarios =
            new Dictionary<Guid, EmployeeAuthorizationScenario>
            {
                [Emp1Id] = FullManager,
                [Emp4Id] = RestrictedEmployee,
                [Emp6Id] = MinimalEmployee
            };

        public static async Task SeedAsync(AppDbContext context, ILogger logger)
        {
            if (await context.Employees.AnyAsync())
            {
                logger.LogInformation("Employees zaten mevcut, atlanıyor.");
                return;
            }

            var employees = new List<Employee>
            {
                CreateEmployee(Emp1Id, "Hasan", "Usta", "Usta Berber", "+905551110001",
                    BusinessSeed.Biz1Id, 1),

                CreateEmployee(Emp2Id, "Emre", "Genç", "Berber", "+905551110002",
                    BusinessSeed.Biz1Id, 2),

                CreateEmployee(Emp3Id, "Murat", "Kıdemli", "Kıdemli Berber", "+905551110003",
                    BusinessSeed.Biz1Id, 3),

                CreateEmployee(Emp4Id, "Selin", "Saç", "Baş Kuaför", "+905551110004",
                    BusinessSeed.Biz2Id, 1),

                CreateEmployee(Emp5Id, "Deniz", "Stil", "Kuaför", "+905551110005",
                    BusinessSeed.Biz2Id, 2),

                CreateEmployee(Emp6Id, "Kaan", "Dövmeci", "Dövme Sanatçısı", "+905551110006",
                    BusinessSeed.Biz3Id, 1),

                CreateEmployee(Emp7Id, "Buse", "Sanat", "Dövme Sanatçısı", "+905551110007",
                    BusinessSeed.Biz3Id, 2),

                CreateEmployee(Emp8Id, "Onur", "Çizim", "Piercing Uzmanı", "+905551110008",
                    BusinessSeed.Biz3Id, 3),

                CreateEmployee(Emp9Id, "İbrahim", "Usta", "Usta Berber", "+905551110009",
                    BusinessSeed.Biz4Id, 1),

                CreateEmployee(Emp10Id, "Aylin", "Diş", "Diş Hekimi", "+905551110010",
                    BusinessSeed.Biz5Id, 1),

                CreateEmployee(Emp11Id, "Cem", "Sağlık", "Diş Hekimi", "+905551110011",
                    BusinessSeed.Biz5Id, 2),

                CreateEmployee(Emp12Id, "Fatma", "Uzman", "Ağda Uzmanı", "+905551110012",
                    BusinessSeed.Biz6Id, 1),

                // Gece vardiyası test verisi: Gece Kuaförü'nün gece personeli.
                CreateEmployee(Emp13Id, "Nur", "Gece", "Gece Vardiyası Kuaförü", "+905551110013",
                    BusinessSeed.Biz7Id, 1)
            };

            // Onur (Emp8) randevu kabul etmiyor
            var onur = employees.First(e => e.Id == Emp8Id);
            onur.MakeUnavailableForBooking();

            await context.Employees.AddRangeAsync(employees);
            await context.SaveChangesAsync();

            // Çalışanları kullanıcılara bağla
            var hasan = employees.First(e => e.Id == Emp1Id);
            var selin = employees.First(e => e.Id == Emp4Id);
            var kaan = employees.First(e => e.Id == Emp6Id);

            var hasanUser = await context.Users.FirstAsync(u => u.Email == "hasan.usta@example.com");
            var selinUser = await context.Users.FirstAsync(u => u.Email == "selin.sac@example.com");
            var kaanUser = await context.Users.FirstAsync(u => u.Email == "kaan.dovmeci@example.com");

            hasan.LinkToUser(hasanUser);
            selin.LinkToUser(selinUser);
            kaan.LinkToUser(kaanUser);

            // Yetkilendirme modülü seed senaryoları: her persona tek bir yetki
            // matrisi olarak tanımlanır ve unit testlerle doğrulanır.
            // - Hasan (Emp1): tam yetkili, kendi işlerini onay beklemeden yapar.
            // - Selin (Emp4): kısıtlı, kendi izin/özel saat değişiklikleri onaya düşer.
            // - Kaan (Emp6): minimal, yalnızca kendi izin talebini oluşturabilir.
            foreach (var (employeeId, scenario) in AuthorizationScenarios)
            {
                scenario.ApplyTo(employees.First(e => e.Id == employeeId));
            }

            await context.SaveChangesAsync();

            logger.LogInformation("Employees seed edildi: {Count} çalışan (3 tanesi kullanıcıya bağlı)", employees.Count);
        }

        private static Employee CreateEmployee(Guid id, string firstName, string lastName,
            string title, string phone, Guid businessId, int displayOrder)
        {
            var employee = new Employee(id, firstName, lastName, new PhoneNumber(phone), businessId);
            employee.SetTitle(title);
            employee.SetDisplayOrder(displayOrder);
            return employee;
        }
    }
}