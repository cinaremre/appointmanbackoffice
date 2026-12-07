using Rezervise.Application.Common.Abstractions;

namespace Rezervise.Tests.Fakes;

public sealed class FakeBookingGuard : IAppointmentBookingGuard
{
    private readonly List<(Guid EmployeeId, DateTime Start, DateTime End, Guid? ExcludeId)> _conflicts = new();

    public void AddConflict(Guid employeeId, DateTime start, DateTime end, Guid? excludeId = null)
        => _conflicts.Add((employeeId, start, end, excludeId));

    public Task<bool> HasConflictAsync(
        Guid employeeId,
        DateTime start,
        DateTime end,
        int fallbackDurationMinutes,
        Guid? excludeAppointmentId = null,
        CancellationToken cancellationToken = default,
        int bufferMinutes = 0)
    {
        var buffer = Math.Max(0, bufferMinutes);
        var candidateEnd = end.AddMinutes(buffer);
        var hasConflict = _conflicts.Any(c =>
            c.EmployeeId == employeeId &&
            (c.ExcludeId is null || c.ExcludeId != excludeAppointmentId) &&
            c.Start < candidateEnd &&
            c.End.AddMinutes(buffer) > start);

        return Task.FromResult(hasConflict);
    }
}
