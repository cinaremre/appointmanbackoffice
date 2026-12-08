using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// Yetkilendirme modülü izin senaryoları. Tüm yaşam döngüsü durumlarını
    /// (onaylı, onay bekleyen, reddedilen, iptal edilen) ve onaylı izin
    /// düzenlemesinin çalışan/sahip ayrımını tek bir test edilebilir listede
    /// üretir. Gerçek ekleme <see cref="SeedAsync"/> içinde yapılır.
    /// </summary>
    public static class EmployeeTimeOffSeed
    {
        /// <summary>Çalışanın onaylı izni düzenlemesi sonrası kullanılan gerekçe.</summary>
        public const string EmployeeEditedApprovedReason = "Çalışan düzenlemesi (yeniden onaya düştü)";

        /// <summary>İşletme sahibinin onaylı izni düzenlemesi sonrası kullanılan gerekçe.</summary>
        public const string OwnerEditedApprovedReason = "Yönetici düzenlemesi (onaylı kaldı)";

        public static async Task SeedAsync(AppDbContext context, ILogger logger)
        {
            if (await context.EmployeeTimeOffs.AnyAsync())
            {
                logger.LogInformation("EmployeeTimeOffs zaten mevcut, atlanıyor.");
                return;
            }

            var timeOffs = BuildScenario(DateTime.UtcNow.Date);

            await context.EmployeeTimeOffs.AddRangeAsync(timeOffs);
            await context.SaveChangesAsync();

            logger.LogInformation("EmployeeTimeOffs seed edildi: {Count} kayıt", timeOffs.Count);
        }

        /// <summary>
        /// Sabit bir referans güne göre tüm izin senaryolarını üretir. Seed akışı
        /// ve unit testler aynı üreticiyi kullanır; böylece testler seed verisinin
        /// gerçekten kapsadığı durumları doğrular.
        /// </summary>
        public static List<EmployeeTimeOff> BuildScenario(DateTime today)
        {
            var timeOffs = new List<EmployeeTimeOff>
            {
                // Yönetici oluşturduğu için onay şartı aranmaz, doğrudan onaylı başlar.
                CreateTimeOff(EmployeeSeed.Emp2Id, BusinessSeed.Biz1Id, UserSeed.Owner1Id,
                    today.AddDays(3), today.AddDays(5),
                    EnumTimeOffType.Vacation, "Yıllık izin (yönetici)", requiresApproval: false),

                // Buse Sanat: 1 günlük hastalık izni (yönetici oluşturdu).
                CreateTimeOff(EmployeeSeed.Emp7Id, BusinessSeed.Biz3Id, UserSeed.Owner3Id,
                    today.AddDays(1), today.AddDays(2),
                    EnumTimeOffType.SickLeave, "Grip (yönetici)", requiresApproval: false),

                // Dr. Cem: 5 günlük tatil (yönetici oluşturdu).
                CreateTimeOff(EmployeeSeed.Emp11Id, BusinessSeed.Biz5Id, UserSeed.Owner2Id,
                    today.AddDays(10), today.AddDays(14),
                    EnumTimeOffType.Vacation, "Tatil (yönetici)", requiresApproval: false),

                // Hasan kendi izin talebini oluşturdu: yönetici onayı bekliyor.
                CreateTimeOff(EmployeeSeed.Emp1Id, BusinessSeed.Biz1Id, UserSeed.EmployeeUser1Id,
                    today.AddDays(7), today.AddDays(8),
                    EnumTimeOffType.PersonalLeave, "Kendi talebi (onay bekliyor)", requiresApproval: true),

                // Selin kendi izin talebini oluşturdu: yönetici onayı bekliyor.
                CreateTimeOff(EmployeeSeed.Emp4Id, BusinessSeed.Biz2Id, UserSeed.EmployeeUser2Id,
                    today.AddDays(9), today.AddDays(9),
                    EnumTimeOffType.PersonalLeave, "Kişisel işler (onay bekliyor)", requiresApproval: true),

                // Kaan'ın talebi yönetici tarafından reddedildi (gerekçe ile).
                CreateRejected(EmployeeSeed.Emp6Id, BusinessSeed.Biz3Id, UserSeed.EmployeeUser3Id,
                    UserSeed.Owner3Id, today.AddDays(12), today.AddDays(12),
                    EnumTimeOffType.Vacation, "Reddedilen talep", "Yoğunluk nedeniyle uygun değil"),

                // Emre'nin onaylı izni sonradan iptal edildi.
                CreateCancelled(EmployeeSeed.Emp2Id, BusinessSeed.Biz1Id, UserSeed.Owner1Id,
                    today.AddDays(18), today.AddDays(19),
                    EnumTimeOffType.Vacation, "İptal edilen izin")
            };

            // Onaylı izni çalışan düzenledi: kayıt yeniden onaya düşer (Pending).
            var editedByEmployee = CreateTimeOff(EmployeeSeed.Emp4Id, BusinessSeed.Biz2Id,
                UserSeed.EmployeeUser2Id, today.AddDays(16), today.AddDays(16),
                EnumTimeOffType.PersonalLeave, EmployeeEditedApprovedReason, requiresApproval: false);
            editedByEmployee.Update(
                editedByEmployee.StartDate,
                editedByEmployee.EndDate,
                isFullDay: true,
                EnumTimeOffType.PersonalLeave,
                EmployeeEditedApprovedReason,
                actorIsOwner: false,
                editorUserId: UserSeed.EmployeeUser2Id);
            timeOffs.Add(editedByEmployee);

            // Onaylı izni işletme sahibi düzenledi: kayıt onaylı kalır (Approved).
            var editedByOwner = CreateTimeOff(EmployeeSeed.Emp1Id, BusinessSeed.Biz1Id,
                UserSeed.EmployeeUser1Id, today.AddDays(20), today.AddDays(21),
                EnumTimeOffType.Vacation, OwnerEditedApprovedReason, requiresApproval: false);
            editedByOwner.Update(
                editedByOwner.StartDate,
                editedByOwner.EndDate,
                isFullDay: true,
                EnumTimeOffType.Vacation,
                OwnerEditedApprovedReason,
                actorIsOwner: true,
                editorUserId: UserSeed.Owner1Id);
            timeOffs.Add(editedByOwner);

            return timeOffs;
        }

        /// <summary>
        /// İzin kaydı oluşturur ve onay akışına sokar. Onay şartı yoksa kayıt
        /// doğrudan onaylı, varsa onay bekleyen durumda başlar.
        /// </summary>
        private static EmployeeTimeOff CreateTimeOff(Guid employeeId, Guid businessId, Guid createdByUserId,
            DateTime start, DateTime end, EnumTimeOffType type, string reason, bool requiresApproval)
        {
            // Tam gün izin: son günün sonuna kadar (bitiş dahil).
            var normalizedStart = start.Date;
            var normalizedEnd = end.Date.AddDays(1).AddTicks(-1);

            var timeOff = new EmployeeTimeOff(
                Guid.NewGuid(), employeeId, businessId, normalizedStart, normalizedEnd,
                true, type, createdByUserId, reason);

            timeOff.Submit(requiresApproval, createdByUserId);
            return timeOff;
        }

        /// <summary>Onay bekleyen talebi yönetici adına reddeder.</summary>
        private static EmployeeTimeOff CreateRejected(Guid employeeId, Guid businessId, Guid createdByUserId,
            Guid reviewerUserId, DateTime start, DateTime end, EnumTimeOffType type,
            string reason, string rejectionReason)
        {
            var timeOff = CreateTimeOff(employeeId, businessId, createdByUserId,
                start, end, type, reason, requiresApproval: true);

            timeOff.Reject(reviewerUserId, rejectionReason);
            return timeOff;
        }

        /// <summary>İptal edilmiş izin kaydı oluşturur.</summary>
        private static EmployeeTimeOff CreateCancelled(Guid employeeId, Guid businessId, Guid createdByUserId,
            DateTime start, DateTime end, EnumTimeOffType type, string reason)
        {
            var timeOff = CreateTimeOff(employeeId, businessId, createdByUserId,
                start, end, type, reason, requiresApproval: false);

            // Uygulama katmanındaki iptal akışıyla aynı overload kullanılır:
            // iptal edilen kayıt soft-delete edilir ve denetimde görünür.
            timeOff.Cancel(createdByUserId.ToString());
            return timeOff;
        }
    }
}
