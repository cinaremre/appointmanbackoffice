using Rezervise.Domain.Entities;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// Yetkilendirme modülü örnek verisi: tarihe özel çalışma saatlerinin
    /// onaylı, onay bekleyen ve kapalı gün senaryolarını gösterir.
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
                // Hasan (işletme yöneticisi tarafından onaylanmış özel gün).
                CreateApproved(UserSeed.Owner1Id, EmployeeSeed.Emp1Id,
                    today.AddDays(3), new TimeSpan(10, 0, 0), new TimeSpan(16, 0, 0),
                    new TimeSpan(12, 0, 0), new TimeSpan(12, 30, 0)),

                // Selin kendi özel gününü oluşturdu; yönetici onayı bekliyor.
                CreatePending(EmployeeSeed.Emp4Id, today.AddDays(4),
                    new TimeSpan(11, 0, 0), new TimeSpan(15, 0, 0)),

                // Selin için yönetici tarafından onaylanmış kapalı gün.
                CreateClosed(EmployeeSeed.Emp4Id, today.AddDays(5)),

                // Kaan kendi özel gününü oluşturdu; onay bekliyor.
                CreatePending(EmployeeSeed.Emp6Id, today.AddDays(6),
                    new TimeSpan(9, 0, 0), new TimeSpan(13, 0, 0))
            };

            await context.EmployeeSpecialWorkingHours.AddRangeAsync(items);
            await context.SaveChangesAsync();

            logger.LogInformation(
                "EmployeeSpecialWorkingHours seed edildi: {Count} kayıt (onaylı/bekleyen/kapalı)",
                items.Count);
        }

        private static EmployeeSpecialWorkingHour CreateApproved(
            Guid approverId,
            Guid employeeId,
            DateTime date,
            TimeSpan start,
            TimeSpan end,
            TimeSpan? breakStart,
            TimeSpan? breakEnd)
        {
            var item = new EmployeeSpecialWorkingHour(
                employeeId, date, start, end, breakStart, breakEnd);

            item.Approve(approverId.ToString());
            return item;
        }

        private static EmployeeSpecialWorkingHour CreatePending(
            Guid employeeId,
            DateTime date,
            TimeSpan start,
            TimeSpan end)
        {
            var item = new EmployeeSpecialWorkingHour(employeeId, date, start, end);
            item.SubmitForApproval();
            return item;
        }

        private static EmployeeSpecialWorkingHour CreateClosed(Guid employeeId, DateTime date)
        {
            var item = new EmployeeSpecialWorkingHour(
                employeeId, date, TimeSpan.Zero, TimeSpan.FromHours(1));
            item.Close();
            return item;
        }
    }
}
