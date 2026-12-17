namespace Rezervise.Application.Features.Capacity;

public record CustomerFacts(int New, int Returning, int GuestVisits, int Reminded, int MissedWithReminder, int WithoutReminder, int MissedWithoutReminder);
public record ServiceMargin(Guid ServiceId, string Currency, decimal Revenue, decimal Refunds, decimal Commission, decimal AfterCommission);
public interface IReportFacts
{
    Task<CustomerFacts> Customers(Guid business, DateTime from, DateTime to, CancellationToken ct);
    Task<IReadOnlyList<ServiceMargin>> Margins(Guid business, DateTime from, DateTime to, CancellationToken ct);
}
