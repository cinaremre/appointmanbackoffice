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
                // Emre Genc: 3 günlük yıllık izin (gelecek, yönetici onaylı)
                CreateTimeOff(EmployeeSeed.Emp2Id, BusinessSeed.Biz1Id, UserSeed.Owner1Id,
                    today.AddDays(3), today.AddDays(5),
                    EnumTimeOffType.Vacation, "Yıllık izin", true, UserSeed.Owner1Id.ToString()),

                // Buse Sanat: 1 günlük hastalık izni (yarın, yönetici onaylı)
                CreateTimeOff(EmployeeSeed.Emp7Id, BusinessSeed.Biz3Id, UserSeed.Owner3Id,
                    today.AddDays(1), today.AddDays(2),
                    EnumTimeOffType.SickLeave, "Grip", true, UserSeed.Owner3Id.ToString()),

                // Dr. Cem: 5 günlük tatil (10 gün sonra, yönetici onaylı)
                CreateTimeOff(EmployeeSeed.Emp11Id, BusinessSeed.Biz5Id, UserSeed.Owner2Id,
                    today.AddDays(10), today.AddDays(14),
                    EnumTimeOffType.Vacation, "Tatil", true, UserSeed.Owner2Id.ToString()),

                // Hasan kendi izin talebini oluşturdu: yönetici onayı bekliyor.
                CreateTimeOff(EmployeeSeed.Emp1Id, BusinessSeed.Biz1Id, UserSeed.EmployeeUser1Id,
                    today.AddDays(7), today.AddDays(8),
                    EnumTimeOffType.PersonalLeave, "Kendi talebi", false, string.Empty),

                // Selin kendi izin talebini oluşturdu: yönetici onayı bekliyor.
                CreateTimeOff(EmployeeSeed.Emp4Id, BusinessSeed.Biz2Id, UserSeed.EmployeeUser2Id,
                    today.AddDays(9), today.AddDays(9),
                    EnumTimeOffType.PersonalLeave, "Kişisel işler", false, string.Empty),

                // Kaan'ın izin talebi yönetici tarafından reddedildi (soft delete).
                CreateRejected(EmployeeSeed.Emp6Id, BusinessSeed.Biz3Id, UserSeed.EmployeeUser3Id,
                    today.AddDays(12), today.AddDays(12),
                    EnumTimeOffType.Vacation, "Reddedilen talep"),

                // Emre'nin onaylı izni sonradan iptal edildi (soft delete).
                CreateCancelled(EmployeeSeed.Emp2Id, BusinessSeed.Biz1Id, UserSeed.Owner1Id,
                    today.AddDays(18), today.AddDays(19),
                    EnumTimeOffType.Vacation, "İptal edilen izin")
            };

            await context.EmployeeTimeOffs.AddRangeAsync(timeOffs);
            await context.SaveChangesAsync();

            logger.LogInformation("EmployeeTimeOffs seed edildi: {Count} kayıt", timeOffs.Count);
        }

        private static EmployeeTimeOff CreateTimeOff(Guid employeeId, Guid businessId, Guid createdByUserId,
            DateTime start, DateTime end, EnumTimeOffType type, string reason, bool approved, string approvedBy)
        {
            // Tam gün izin: son günün sonuna kadar (bitiş dahil).
            var normalizedStart = start.Date;
            var normalizedEnd = end.Date.AddDays(1).AddTicks(-1);

            var timeOff = new EmployeeTimeOff(
                Guid.NewGuid(), employeeId, businessId, normalizedStart, normalizedEnd,
                true, type, createdByUserId, reason);

            if (approved)
                timeOff.Approve(approvedBy);

            return timeOff;
        }

        private static EmployeeTimeOff CreateRejected(Guid employeeId, Guid businessId, Guid createdByUserId,
            DateTime start, DateTime end, EnumTimeOffType type, string reason)
        {
            var timeOff = CreateTimeOff(employeeId, businessId, createdByUserId,
                start, end, type, reason, false, string.Empty);

            // Reddedilen izin soft-delete edilir; yönetici listesinde "Rejected" görünür.
            timeOff.Reject();
            return timeOff;
        }

        private static EmployeeTimeOff CreateCancelled(Guid employeeId, Guid businessId, Guid createdByUserId,
            DateTime start, DateTime end, EnumTimeOffType type, string reason)
        {
            var timeOff = CreateTimeOff(employeeId, businessId, createdByUserId,
                start, end, type, reason, false, string.Empty);

            timeOff.Cancel(createdByUserId.ToString());
            return timeOff;
        }
    }
}
