using MediatR;
using Rezervise.Application.Features.Appointments.Queries.GetAvailableSlots;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Capacity;

public record WaitlistSettings(bool AutoOffer, int MaxCandidates, int OfferTtlMinutes, string PriorityRule = "FIFO");
public record WaitlistQuery(Guid BusinessId, string Section, WaitlistSettings? Input = null, EnumWaitlistEntryStatus? Status = null) : IRequest<Result<object>>;
public record DeclineOffer(Guid Id) : IRequest<Result<object>>;

public sealed class WaitlistHandler(CapacityScope scope, IUnitOfWork db, IDateTimeService clock)
    : IRequestHandler<WaitlistQuery, Result<object>>, IRequestHandler<DeclineOffer, Result<object>>
{
    public async Task<Result<object>> Handle(DeclineOffer q, CancellationToken ct)
    {
        var offer = await db.Repository<WaitlistOffer>().GetByIdAsync(q.Id, ct);
        var entry = offer == null ? null : await db.Repository<WaitlistEntry>().GetByIdAsync(offer.WaitlistEntryId, ct);
        if (offer == null || offer.IsDeleted || entry == null || entry.IsDeleted || entry.BusinessId != offer.BusinessId || entry.CustomerId != scope.Actor)
            return Result<object>.Failure(Error.Forbidden());
        if (offer.Status != EnumWaitlistOfferStatus.Pending || offer.ExpiresAt <= clock.UtcNow)
            return Result<object>.Failure(Error.Conflict("Teklif artık geçerli değil."));
        offer.Decline(clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return Result<object>.Success(offer.Id);
    }

    public async Task<Result<object>> Handle(WaitlistQuery q, CancellationToken ct)
    {
        var access = await scope.Check(q.BusinessId, q.Input?.AutoOffer == true ? FeatureCodes.WaitlistAutomation : null, ct, q.Input != null);
        if (access.IsFailure) return Result<object>.Failure(access.Error!);
        var b = access.Value!;
        if (q.Input is { } p)
        {
            if (p.MaxCandidates is < 1 or > 50 || p.OfferTtlMinutes is < 1 or > 1440 || p.PriorityRule is not ("FIFO" or "Recent" or "Package" or "Reliability"))
                return Result<object>.Failure(Error.Validation("Aday sayısı, süre veya öncelik geçersiz."));
            b.WaitlistPriority = p.PriorityRule;
            b.AutoOffer = p.AutoOffer; b.MaxCandidates = p.MaxCandidates; b.OfferTtlMinutes = p.OfferTtlMinutes;
            await db.SaveChangesAsync(ct);
        }
        if (q.Section == "entries")
            return Result<object>.Success((await db.Repository<WaitlistEntry>().FindAsync(x => x.BusinessId == b.Id && !x.IsDeleted &&
                (q.Status == null || x.Status == q.Status), ct)).OrderBy(x => x.CreatedAt));
        if (q.Section == "offers")
            return Result<object>.Success((await db.Repository<WaitlistOffer>().FindAsync(x => x.BusinessId == b.Id && !x.IsDeleted, ct)).OrderByDescending(x => x.CreatedAt));
        return Result<object>.Success(new WaitlistSettings(b.AutoOffer, b.MaxCandidates, b.OfferTtlMinutes, b.WaitlistPriority));
    }
}

public sealed class WaitlistSweep(IUnitOfWork db, IFeatureAccessService features, IDateTimeService clock, IEmailQueue email, ISender? mediator = null, Messaging? messaging = null)
{
    private async Task<WaitlistEntry?> Choose(List<WaitlistEntry> fifo, Business business, DateTime start, CancellationToken ct)
    {
        if (fifo.Count < 2 || business.WaitlistPriority == "FIFO") return fifo.FirstOrDefault();
        var ids = fifo.Select(x => x.CustomerId).Distinct().ToArray();
        if (business.WaitlistPriority == "Package")
        {
            var packages = await db.Repository<CustomerPackage>().FindAsync(x => !x.IsDeleted && x.BusinessId == business.Id &&
                ids.Contains(x.CustomerId) && x.Status == EnumCustomerPackageStatus.Active && x.ExpiresAt > start, ct);
            var owners = packages.Select(x => x.CustomerId).ToHashSet();
            return fifo.FirstOrDefault(x => owners.Contains(x.CustomerId)) ?? fifo[0];
        }

        var history = await db.Repository<Appointment>().FindAsync(x => !x.IsDeleted && x.BusinessId == business.Id &&
            x.UserId.HasValue && ids.Contains(x.UserId.Value) && x.AppointmentDate < clock.UtcNow, ct);
        var visits = history.ToLookup(x => x.UserId!.Value);
        // MaxBy eşit değerlerde ilk adayı korur.
        return business.WaitlistPriority == "Recent"
            ? fifo.MaxBy(x => visits[x.CustomerId].Where(a => a.Status == EnumAppointmentStatus.Completed)
                .Max(a => (DateTime?)a.AppointmentDate) ?? DateTime.MinValue)
            : fifo.MaxBy(x => Reliability.Calculate(visits[x.CustomerId], false).Score);
    }

    private async Task Reconcile(CancellationToken ct)
    {
        if (mediator == null) return;
        var today = clock.ToBusinessLocalTime(clock.UtcNow).Date;
        var changes = await db.Repository<CalendarChange>().FindAsync(x => !x.Processed && !x.IsDeleted, ct);
        foreach (var change in changes.OrderBy(x => x.CreatedAt).Take(25))
        {
            change.Processed = true;
            var id = change.BusinessId;
            if (change.UntilLocal.Date < today || await db.Repository<Business>().GetByIdAsync(id, ct) is not { AutoOffer: true, IsDeleted: false }
                || !await features.IsEnabledAsync(id, FeatureCodes.WaitlistAutomation, ct)) continue;
            var entries = await db.Repository<WaitlistEntry>().FindAsync(x => x.BusinessId == id && x.Status == EnumWaitlistEntryStatus.Active && !x.IsDeleted, ct);
            var staff = await db.Repository<Employee>().FindAsync(x => x.BusinessId == id && x.IsActive && !x.IsDeleted &&
                (change.EmployeeId == null || x.Id == change.EmployeeId), ct);
            foreach (var person in staff)
                foreach (var group in entries.Where(x => x.PreferredEmployeeId == null || x.PreferredEmployeeId == person.Id).GroupBy(x => x.ServiceId))
                {
                    var date = change.FromLocal.Date < today ? today : change.FromLocal.Date;
                    for (var cursor = date; cursor <= change.UntilLocal.Date && cursor < date.AddDays(31); cursor = cursor.AddDays(1))
                    {
                        var result = await mediator.Send(new GetAvailableSlotsQuery { BusinessId = id, ServiceId = group.Key, EmployeeId = person.Id, Date = clock.ToUtc(cursor) }, ct);
                        var first = result.Value?.FirstOrDefault(x => x.IsAvailable && x.StartTime > clock.UtcNow &&
                            x.StartTime >= clock.ToUtc(change.FromLocal) && x.EndTime <= clock.ToUtc(change.UntilLocal.TimeOfDay == TimeSpan.Zero
                                ? change.UntilLocal.Date.AddDays(1) : change.UntilLocal) && group.Any(e => e.MatchesSlot(x.StartTime)));
                        if (first == null) continue;
                        var slots = db.Repository<ReleasedSlot>();
                        if (!(await slots.FindAsync(x => x.BusinessId == id && x.EmployeeId == person.Id && x.SlotStart == first.StartTime && !x.Closed, ct)).Any())
                            await slots.AddAsync(new ReleasedSlot { BusinessId = id, ServiceId = group.Key, EmployeeId = person.Id, SlotStart = first.StartTime }, ct);
                        break;
                    }
                }
            await db.SaveChangesAsync(ct);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task Run(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var offers = db.Repository<WaitlistOffer>();
        var expired = await offers.FindAsync(x => x.Status == EnumWaitlistOfferStatus.Pending && x.ExpiresAt <= now && !x.IsDeleted, ct);
        foreach (var offer in expired) offer.Expire(now);
        await db.SaveChangesAsync(ct);
        await Reconcile(ct);
        var slots = await db.Repository<ReleasedSlot>().FindAsync(x => !x.Closed && !x.IsDeleted, ct);
        foreach (var slot in slots.OrderBy(x => x.SlotStart))
        {
            var business = await db.Repository<Business>().GetByIdAsync(slot.BusinessId, ct);
            if (business is not { AutoOffer: true, IsDeleted: false, IsActive: true } ||
                !await features.IsEnabledAsync(slot.BusinessId, FeatureCodes.WaitlistAutomation, ct)) continue;
            var validUntil = slot.SlotStart;
            var target = await db.ExecuteInTransactionAsync(async token =>
            {
                var existing = await offers.FindAsync(x => x.BusinessId == slot.BusinessId && x.SlotStart == slot.SlotStart && (x.EmployeeId == null || x.EmployeeId == slot.EmployeeId) && !x.IsDeleted, token);
                if (existing.Any(x => x.Status == EnumWaitlistOfferStatus.Pending)) return (Guid?)null;
                if (slot.SlotStart <= now || slot.Offers >= business.MaxCandidates || existing.Any(x => x.Status == EnumWaitlistOfferStatus.Accepted) ||
                    mediator == null && (await db.Repository<Appointment>().FindAsync(x => x.BusinessId == slot.BusinessId && x.EmployeeId == slot.EmployeeId &&
                        x.AppointmentDate <= slot.SlotStart && x.EndTime > slot.SlotStart && !x.IsDeleted &&
                        (x.Status == EnumAppointmentStatus.Pending || x.Status == EnumAppointmentStatus.Confirmed), token)).Count > 0)
                {
                    slot.Closed = true;
                    return null;
                }
                if (mediator != null)
                {
                    var check = await mediator.Send(new GetAvailableSlotsQuery
                    {
                        BusinessId = business.Id,
                        EmployeeId = slot.EmployeeId,
                        ServiceId = slot.ServiceId,
                        Date = slot.SlotStart
                    }, token);
                    if (check.IsFailure || !check.Value!.Any(x => x.StartTime == slot.SlotStart && x.IsAvailable)) return null;
                }
                var candidates = await db.Repository<WaitlistEntry>().FindAsync(x => x.BusinessId == slot.BusinessId && x.ServiceId == slot.ServiceId &&
                    (x.PreferredEmployeeId == null || x.PreferredEmployeeId == slot.EmployeeId) && x.Status == EnumWaitlistEntryStatus.Active && !x.IsDeleted, token);
                var eligible = candidates.Where(x => x.MatchesSlot(slot.SlotStart) && existing.All(o => o.WaitlistEntryId != x.Id))
                    .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToList();
                var next = await Choose(eligible, business, slot.SlotStart, token);
                if (next == null) { slot.Closed = true; return null; }
                var expiry = now.AddMinutes(business.OfferTtlMinutes);
                validUntil = expiry < slot.SlotStart ? expiry : slot.SlotStart;
                await offers.AddAsync(new WaitlistOffer(next.Id, business.Id, slot.SlotStart, validUntil, now)
                { EmployeeId = slot.EmployeeId }, token);
                slot.Offers++;
                return next.CustomerId;
            }, System.Data.IsolationLevel.Serializable, ct);
            if (target is not Guid user || await db.Repository<User>().GetByIdAsync(user, ct) is not { IsDeleted: false } recipient) continue;
            var body = $"{clock.ToBusinessLocalTime(slot.SlotStart):dd.MM.yyyy HH:mm} için boşluk açıldı. Teklifi uygulamadan yanıtlayabilirsiniz.";
            var mailed = recipient.Email is string address && email.TryEnqueue(new Common.Models.EmailMessage
            {
                To = address,
                Subject = "Bekleme listesi teklifi",
                HtmlBody = body
            });
            if (messaging != null && (!mailed || !business.FreeChannelsFirst))
                await messaging.Notify(business, recipient, "Waitlist", body, validUntil, false, ct);
        }
    }
}
