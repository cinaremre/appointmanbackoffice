using Microsoft.EntityFrameworkCore;
using Rezervise.Infrastructure.Persistence.Context;
using Rezervise.Application.Features.Capacity;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;

namespace Rezervise.Infrastructure.Services;

public sealed class ReportFacts(AppDbContext db) : IReportFacts
{
    public async Task<CustomerFacts> Customers(Guid business, DateTime start, DateTime to, CancellationToken ct)
    {
        var appointments = db.Set<Appointment>().AsNoTracking().Where(x => x.BusinessId == business && !x.IsDeleted && x.AppointmentDate < to);
        var visits = appointments.Where(x => x.Status == EnumAppointmentStatus.Completed && x.UserId != null)
            .GroupBy(x => x.UserId).Select(g => new { First = g.Min(x => x.AppointmentDate), Last = g.Max(x => x.AppointmentDate) });
        var first = await visits.CountAsync(x => x.First >= start,ct);
        var repeat = await visits.CountAsync(x => x.First < start && x.Last >= start,ct);
        var reminders = db.Set<MessageLog>().AsNoTracking().Where(x => x.BusinessId == business && !x.IsDeleted &&
            x.Template == "Reminder" && x.DeliveredAt != null && x.AppointmentId != null).Select(x => x.AppointmentId).Distinct();
        var outcomes = await (from a in appointments
            where a.AppointmentDate >= start && (a.Status == EnumAppointmentStatus.Completed || a.Status == EnumAppointmentStatus.NoShow)
            join r in reminders on (Guid?)a.Id equals r into matching
            from r in matching.DefaultIfEmpty()
            group a by new { Reminded = r != null, Guest = a.UserId == null, Missed = a.Status == EnumAppointmentStatus.NoShow } into g
            select new { g.Key.Reminded, g.Key.Guest, g.Key.Missed, Count = g.Count() }).ToListAsync(ct);
        return new(first,repeat,outcomes.Where(x => x.Guest).Sum(x => x.Count),
            outcomes.Where(x => x.Reminded).Sum(x => x.Count),outcomes.Where(x => x.Reminded && x.Missed).Sum(x => x.Count),
            outcomes.Where(x => !x.Reminded).Sum(x => x.Count),outcomes.Where(x => !x.Reminded && x.Missed).Sum(x => x.Count));
    }

    public async Task<IReadOnlyList<ServiceMargin>> Margins(Guid business, DateTime start, DateTime to, CancellationToken ct)
    {
        var sales = db.Set<Sale>().AsNoTracking().Where(x => x.BusinessId == business && !x.IsDeleted && x.Status == EnumSaleStatus.Completed
            && x.AppointmentId != null && x.SoldAt >= start && x.SoldAt < to);
        var refunds = db.Set<Payment>().Where(x => x.BusinessId == business && !x.IsDeleted && x.IsRefund)
            .GroupBy(x => x.SaleId).Select(g => new { SaleId = g.Key, Total = g.Sum(x => x.Amount) });
        var earnings = db.Set<CommissionAccrual>().Where(x => x.BusinessId == business && !x.IsDeleted &&
            x.AppointmentId != null && x.Status != EnumCommissionAccrualStatus.Reversed);
        var totals = await (from sale in sales
            join a in db.Set<Appointment>().Where(x => x.BusinessId == business && !x.IsDeleted) on sale.AppointmentId equals a.Id
            join f in refunds on sale.Id equals f.SaleId into refunded
            from f in refunded.DefaultIfEmpty()
            join e in earnings on a.Id equals e.AppointmentId into accrued
            from e in accrued.DefaultIfEmpty()
            group new { sale, f, e } by new { a.ServiceId, sale.Currency } into g
            select new { g.Key.ServiceId, g.Key.Currency, Gross = g.Sum(x => x.sale.GrandTotal),
                Refund = g.Sum(x => (decimal?)x.f.Total ?? 0), Commission = g.Sum(x => (decimal?)x.e.CommissionAmount ?? 0) }).ToListAsync(ct);
        return totals.Select(x => new ServiceMargin(x.ServiceId,x.Currency,x.Gross,x.Refund,x.Commission,x.Gross-x.Refund-x.Commission)).ToList();
    }
}
