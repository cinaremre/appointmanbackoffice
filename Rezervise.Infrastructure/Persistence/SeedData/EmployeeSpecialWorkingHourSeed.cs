using Rezervise.Domain.Entities;
using Rezervise.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Rezervise.Infrastructure.Persistence.SeedData
{
    /// <summary>
    /// Yetkilendirme modülü örnek verisi: tarihe özel çalışma saatlerinin
    /// onaylı, onay bekleyen, reddedilen ve kapalı gün senaryolarını gösterir.
    /// Onay bekleyen kayıtlar müsaitlik hesabına dahil edilmez; onay şartı
    /// kapalıyken çalışanın kendi oluşturduğu kayıt doğrudan onaylıdır.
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

            var items = BuildScenario(DateTime.UtcNow.Date);

            await context.EmployeeSpecialWorkingHours.AddRangeAsync(items);
            await context.SaveChangesAsync();

            logger.LogInformation(
                "EmployeeSpecialWorkingHours seed edildi: {Count} kayıt (onaylı/bekleyen/reddedilen/kapalı)",
                items.Count);
        }

        /// <summary>
        /// Sabit bir referans güne göre tüm özel çalışma saati senaryolarını
        /// üretir. Seed akışı ve unit testler aynı üreticiyi kullanır.
        /// </summary>
        public static List<EmployeeSpecialWorkingHour> BuildScenario(DateTime today)
        {
            return new List<EmployeeSpecialWorkingHour>
            {
                // Hasan: işletme yöneticisi tarafından oluşturuldu, onay şartı yok.
                CreateApproved(UserSeed.Owner1Id, EmployeeSeed.Emp1Id,
                    today.AddDays(3), new TimeSpan(10, 0, 0), new TimeSpan(16, 0, 0),
                    new TimeSpan(12, 0, 0), new TimeSpan(12, 30, 0)),

                // Selin kendi özel gününü oluşturdu; yönetici onayı bekliyor.
                CreatePending(EmployeeSeed.Emp4Id, today.AddDays(4),
                    new TimeSpan(11, 0, 0), new TimeSpan(15, 0, 0)),

                // Selin için işletme sahibi (Beşiktaş Kuaför → Owner2) tarafından onaylanmış kapalı gün.
                CreateApprovedClosed(UserSeed.Owner2Id, EmployeeSeed.Emp4Id, today.AddDays(5)),

                // Kaan kendi özel gününü oluşturdu; onay bekliyor.
                CreatePending(EmployeeSeed.Emp6Id, today.AddDays(6),
                    new TimeSpan(9, 0, 0), new TimeSpan(13, 0, 0)),

                // Hasan'ın ikinci onaylı özel günü (molasız).
                CreateApproved(UserSeed.Owner1Id, EmployeeSeed.Emp1Id,
                    today.AddDays(8), new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
                    null, null),

                // Selin'in onaylı uzun günü (işletme sahibi Owner2).
                CreateApproved(UserSeed.Owner2Id, EmployeeSeed.Emp4Id,
                    today.AddDays(11), new TimeSpan(10, 0, 0), new TimeSpan(14, 0, 0),
                    null, null),

                // Kaan'ın talebi yönetici tarafından reddedildi.
                CreateRejected(UserSeed.Owner3Id, EmployeeSeed.Emp6Id, today.AddDays(13),
                    new TimeSpan(9, 0, 0), new TimeSpan(12, 0, 0), "Vardiya çakışması"),

                // Hasan onay şartı kapalıyken kendi özel gününü oluşturdu:
                // doğrudan onaylı, çalışan talebi kaydı.
                CreateEmployeeAutoApproved(UserSeed.EmployeeUser1Id, EmployeeSeed.Emp1Id,
                    today.AddDays(15), new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0))
            };
        }

        /// <summary>Onay şartı olmadan oluşturulan (doğrudan onaylı) özel gün.</summary>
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

        /// <summary>Çalışanın onay şartı kapalıyken oluşturduğu, otomatik onaylı özel gün.</summary>
        private static EmployeeSpecialWorkingHour CreateEmployeeAutoApproved(
            Guid employeeUserId,
            Guid employeeId,
            DateTime date,
            TimeSpan start,
            TimeSpan end)
        {
            var item = new EmployeeSpecialWorkingHour(employeeId, date, start, end);
            item.Submit(requiresApproval: false, requestedByUserId: employeeUserId);
            return item;
        }

        /// <summary>Yönetici tarafından onaylanan kapalı gün.</summary>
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

        /// <summary>Çalışanın kendi oluşturduğu, onay bekleyen özel gün.</summary>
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

        /// <summary>Yönetici tarafından reddedilen özel gün talebi.</summary>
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
