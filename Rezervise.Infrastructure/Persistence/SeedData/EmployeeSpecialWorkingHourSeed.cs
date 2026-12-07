using Rezervise.Domain.Entities;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// Yetkilendirme modülü örnek verisi: tarihe özel çalışma saatlerinin
    /// onaylı, onay bekleyen, reddedilen ve kapalı gün senaryolarını gösterir.
    /// Onay bekleyen kayıtlar müsaitlik hesabına dahil edilmez.
    /// </summary>
    public static class EmployeeSpecialWorkingHourSeed
    {
        public static async Task SeedAsync(AppDbContext context, ILogger logger)
        {
            if (await context.EmployeeSpecialWorkingHours.AnyAsync())
            {
                logger.LogInformation("EmployeeSpecialWorkingHours zaten mevcut, atlanıyor.");
                return;
            }

            var today = DateTime.UtcNow.Date;

            var items = new List<EmployeeSpecialWorkingHour>
            {
                // Hasan: isletme yoneticisi tarafindan olusturuldu, onay sarti yok.
                CreateApproved(UserSeed.Owner1Id, EmployeeSeed.Emp1Id,
                    today.AddDays(3), new TimeSpan(10, 0, 0), new TimeSpan(16, 0, 0),
                    new TimeSpan(12, 0, 0), new TimeSpan(12, 30, 0)),

                // Selin kendi ozel gununu olusturdu; yonetici onayi bekliyor.
                CreatePending(EmployeeSeed.Emp4Id, today.AddDays(4),
                    new TimeSpan(11, 0, 0), new TimeSpan(15, 0, 0)),

                // Selin icin yonetici tarafindan onaylanmis kapali gun.
                CreateApprovedClosed(UserSeed.Owner1Id, EmployeeSeed.Emp4Id, today.AddDays(5)),

                // Kaan kendi ozel gununu olusturdu; onay bekliyor.
                CreatePending(EmployeeSeed.Emp6Id, today.AddDays(6),
                    new TimeSpan(9, 0, 0), new TimeSpan(13, 0, 0)),

                // Hasan'in ikinci onayli ozel gunu (molasiz).
                CreateApproved(UserSeed.Owner1Id, EmployeeSeed.Emp1Id,
                    today.AddDays(8), new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
                    null, null),

                // Selin'in onayli uzun gunu.
                CreateApproved(UserSeed.Owner1Id, EmployeeSeed.Emp4Id,
                    today.AddDays(11), new TimeSpan(10, 0, 0), new TimeSpan(14, 0, 0),
                    null, null),

                // Kaan'in talebi yonetici tarafindan reddedildi.
                CreateRejected(UserSeed.Owner3Id, EmployeeSeed.Emp6Id, today.AddDays(13),
                    new TimeSpan(9, 0, 0), new TimeSpan(12, 0, 0), "Vardiya çakışması")
            };

            await context.EmployeeSpecialWorkingHours.AddRangeAsync(items);
            await context.SaveChangesAsync();

            logger.LogInformation(
                "EmployeeSpecialWorkingHours seed edildi: {Count} kayıt (onaylı/bekleyen/reddedilen/kapalı)",
                items.Count);
        }

        /// <summary>Onay sarti olmadan olusturulan (dogrudan onayli) ozel gun.</summary>
        private static EmployeeSpecialWorkingHour CreateApproved(
            Guid ownerId,
            Guid employeeId,
            DateTime date,
            TimeSpan start,
            TimeSpan end,
            TimeSpan? breakStart,
            TimeSpan? breakEnd)
        {
            var item = new EmployeeSpecialWorkingHour(
                employeeId, date, start, end, breakStart, breakEnd);

            item.Submit(requiresApproval: false, requestedByUserId: ownerId);
            return item;
        }

        /// <summary>Yonetici tarafindan onaylanan kapali gun.</summary>
        private static EmployeeSpecialWorkingHour CreateApprovedClosed(
            Guid ownerId,
            Guid employeeId,
            DateTime date)
        {
            var item = new EmployeeSpecialWorkingHour(
                employeeId, date, TimeSpan.Zero, TimeSpan.FromHours(1));

            item.Close();
            item.Submit(requiresApproval: false, requestedByUserId: ownerId);
            return item;
        }

        /// <summary>Calisanin kendi olusturdugu, onay bekleyen ozel gun.</summary>
        private static EmployeeSpecialWorkingHour CreatePending(
            Guid employeeId,
            DateTime date,
            TimeSpan start,
            TimeSpan end)
        {
            var item = new EmployeeSpecialWorkingHour(employeeId, date, start, end);
            item.Submit(requiresApproval: true, requestedByUserId: null);
            return item;
        }

        /// <summary>Yonetici tarafindan reddedilen ozel gun talebi.</summary>
        private static EmployeeSpecialWorkingHour CreateRejected(
            Guid reviewerUserId,
            Guid employeeId,
            DateTime date,
            TimeSpan start,
            TimeSpan end,
            string rejectionReason)
        {
            var item = new EmployeeSpecialWorkingHour(employeeId, date, start, end);
            item.Submit(requiresApproval: true, requestedByUserId: null);
            item.Reject(reviewerUserId, rejectionReason);
            return item;
        }
    }
}
