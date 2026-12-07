using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    public static class EmployeeTimeOffSeed
    {
        public static async Task SeedAsync(AppDbContext context, ILogger logger)
        {
            if (await context.EmployeeTimeOffs.AnyAsync())
            {
                logger.LogInformation("EmployeeTimeOffs zaten mevcut, atlanıyor.");
                return;
            }

            var today = DateTime.UtcNow.Date;

            var timeOffs = new List<EmployeeTimeOff>
            {
                // Emre Genc: 3 gunluk yillik izin. Yonetici olusturdugu icin
                // onay sarti aranmaz, dogrudan onayli baslar.
                CreateTimeOff(EmployeeSeed.Emp2Id, BusinessSeed.Biz1Id, UserSeed.Owner1Id,
                    today.AddDays(3), today.AddDays(5),
                    EnumTimeOffType.Vacation, "Yıllık izin", requiresApproval: false),

                // Buse Sanat: 1 gunluk hastalik izni (yonetici olusturdu).
                CreateTimeOff(EmployeeSeed.Emp7Id, BusinessSeed.Biz3Id, UserSeed.Owner3Id,
                    today.AddDays(1), today.AddDays(2),
                    EnumTimeOffType.SickLeave, "Grip", requiresApproval: false),

                // Dr. Cem: 5 gunluk tatil (yonetici olusturdu).
                CreateTimeOff(EmployeeSeed.Emp11Id, BusinessSeed.Biz5Id, UserSeed.Owner2Id,
                    today.AddDays(10), today.AddDays(14),
                    EnumTimeOffType.Vacation, "Tatil", requiresApproval: false),

                // Hasan kendi izin talebini olusturdu: yonetici onayi bekliyor.
                CreateTimeOff(EmployeeSeed.Emp1Id, BusinessSeed.Biz1Id, UserSeed.EmployeeUser1Id,
                    today.AddDays(7), today.AddDays(8),
                    EnumTimeOffType.PersonalLeave, "Kendi talebi", requiresApproval: true),

                // Selin kendi izin talebini olusturdu: yonetici onayi bekliyor.
                CreateTimeOff(EmployeeSeed.Emp4Id, BusinessSeed.Biz2Id, UserSeed.EmployeeUser2Id,
                    today.AddDays(9), today.AddDays(9),
                    EnumTimeOffType.PersonalLeave, "Kişisel işler", requiresApproval: true),

                // Kaan'in talebi yonetici tarafindan reddedildi (gerekce ile).
                CreateRejected(EmployeeSeed.Emp6Id, BusinessSeed.Biz3Id, UserSeed.EmployeeUser3Id,
                    UserSeed.Owner3Id, today.AddDays(12), today.AddDays(12),
                    EnumTimeOffType.Vacation, "Reddedilen talep", "Yoğunluk nedeniyle uygun değil"),

                // Emre'nin onaylı izni sonradan iptal edildi.
                CreateCancelled(EmployeeSeed.Emp2Id, BusinessSeed.Biz1Id, UserSeed.Owner1Id,
                    today.AddDays(18), today.AddDays(19),
                    EnumTimeOffType.Vacation, "İptal edilen izin")
            };

            await context.EmployeeTimeOffs.AddRangeAsync(timeOffs);
            await context.SaveChangesAsync();

            logger.LogInformation("EmployeeTimeOffs seed edildi: {Count} kayıt", timeOffs.Count);
        }

        /// <summary>
        /// Izin kaydi olusturur ve onay akisina sokar. Onay sarti yoksa kayit
        /// dogrudan onayli, varsa onay bekleyen durumda baslar.
        /// </summary>
        private static EmployeeTimeOff CreateTimeOff(Guid employeeId, Guid businessId, Guid createdByUserId,
            DateTime start, DateTime end, EnumTimeOffType type, string reason, bool requiresApproval)
        {
            // Tam gun izin: son gunun sonuna kadar (bitis dahil).
            var normalizedStart = start.Date;
            var normalizedEnd = end.Date.AddDays(1).AddTicks(-1);

            var timeOff = new EmployeeTimeOff(
                Guid.NewGuid(), employeeId, businessId, normalizedStart, normalizedEnd,
                true, type, createdByUserId, reason);

            timeOff.Submit(requiresApproval, createdByUserId);
            return timeOff;
        }

        /// <summary>Onay bekleyen talebi yonetici adina reddeder.</summary>
        private static EmployeeTimeOff CreateRejected(Guid employeeId, Guid businessId, Guid createdByUserId,
            Guid reviewerUserId, DateTime start, DateTime end, EnumTimeOffType type,
            string reason, string rejectionReason)
        {
            var timeOff = CreateTimeOff(employeeId, businessId, createdByUserId,
                start, end, type, reason, requiresApproval: true);

            timeOff.Reject(reviewerUserId, rejectionReason);
            return timeOff;
        }

        /// <summary>Iptal edilmis izin kaydi olusturur.</summary>
        private static EmployeeTimeOff CreateCancelled(Guid employeeId, Guid businessId, Guid createdByUserId,
            DateTime start, DateTime end, EnumTimeOffType type, string reason)
        {
            var timeOff = CreateTimeOff(employeeId, businessId, createdByUserId,
                start, end, type, reason, requiresApproval: false);

            timeOff.Cancel(createdByUserId);
            return timeOff;
        }
    }
}
