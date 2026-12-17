using Rezervise.Domain.Exceptions;

namespace Rezervise.Domain.Entities;

public sealed class PriceRule : BaseEntity
{
    public Guid BusinessId { get; init; }
    public Guid? ServiceId { get; init; }
    public Guid? EmployeeId { get; init; }
    public DayOfWeek? DayOfWeek { get; init; }
    public TimeOnly? TimeFrom { get; init; }
    public TimeOnly? TimeTo { get; init; }
    public int LeadTimeMin { get; init; }
    public int? LeadTimeMax { get; init; }
    public string DiscountType { get; init; } = "Percent";
    public decimal DiscountValue { get; init; }
    public int? MaxUses { get; init; }
    public int Uses { get; private set; }
    public DateTime? ValidFrom { get; init; }
    public DateTime? ValidTo { get; init; }
    public bool IsActive { get; init; } = true;
    public int Priority { get; init; }

    public bool Valid => DiscountValue > 0 && (DiscountType == "Fixed" || DiscountType == "Percent" && DiscountValue <= 100)
        && LeadTimeMin >= 0 && !(LeadTimeMax < LeadTimeMin) && !(MaxUses <= 0)
        && !(TimeFrom >= TimeTo) && !(ValidFrom >= ValidTo) && (DayOfWeek == null || Enum.IsDefined(DayOfWeek.Value));

    public bool Matches(Guid service, Guid employee, DateTime slot, DateTime local, DateTime now)
    {
        var lead = (slot - now).TotalMinutes;
        var time = TimeOnly.FromDateTime(local);
        return Valid && !IsDeleted && IsActive && !(Uses >= MaxUses)
            && (ServiceId == null || service == ServiceId) && (EmployeeId == null || employee == EmployeeId)
            && (DayOfWeek == null || local.DayOfWeek == DayOfWeek)
            && !(time < TimeFrom || time >= TimeTo || slot < ValidFrom || slot >= ValidTo)
            && lead >= LeadTimeMin && !(lead > LeadTimeMax);
    }

    public decimal Discount(decimal price) => Math.Min(price,
        Math.Round(DiscountType == "Fixed" ? DiscountValue : price * DiscountValue / 100, 2, MidpointRounding.AwayFromZero));

    public void Release() => Uses = Math.Max(0, Uses - 1);

    public void Apply()
    {
        if (!Valid || Uses >= MaxUses) throw new DomainException("İndirim sınırı aşıldı.");
        Uses++;
    }
}

public sealed class Resource : BaseEntity
{
    public Guid BusinessId { get; init; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "Room";
    public int Capacity { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}

public sealed class ServiceResource : BaseEntity
{
    public Guid ServiceId { get; init; }
    public Guid ResourceId { get; init; }
    public int Quantity { get; set; }
}

public sealed class AppointmentResource : BaseEntity
{
    public Guid AppointmentId { get; init; }
    public Guid ResourceId { get; init; }
    public int Quantity { get; init; }
}

public sealed class WalkInEntry : BaseEntity
{
    public Guid BusinessId { get; init; }
    public string Name { get; init; } = "";
    public string? Phone { get; init; }
    public Guid? ServiceId { get; init; }
    public Guid? EmployeeId { get; init; }
    public DateTime JoinedAt { get; init; }
    public DateTime? CalledAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public string Status { get; private set; } = "Waiting";

    public bool Advance(string action, DateTime now)
    {
        switch (action, Status)
        {
            case ("call", "Waiting"): CalledAt = now; Status = "Called"; break;
            case ("complete", "Called"): CompletedAt = now; Status = "Completed"; break;
            case ("cancel", "Waiting" or "Called"): Status = "Cancelled"; break;
            default: return false;
        }
        return true;
    }
}

public sealed class RecurringAppointmentSeries : BaseEntity
{
    public Guid BusinessId { get; init; }
    public Guid CreatedBy { get; init; }
    public Guid? UserId { get; init; }
    public string? GuestFirstName { get; init; }
    public string? GuestLastName { get; init; }
    public string? GuestPhoneNumber { get; init; }
    public Guid EmployeeId { get; init; }
    public Guid ServiceId { get; init; }
    public DateTime StartsAt { get; init; }
    public DateTime? UntilDate { get; init; }
    public int Occurrences { get; init; }
    public int Interval { get; init; } = 1;
    public string Frequency { get; init; } = "Weekly";
    public string Status { get; set; } = "Active";
    public string? RequestKey { get; init; }

    public IEnumerable<DateTime> Slots()
    {
        for (var i = 0; i < Math.Min(Occurrences, 12); i++)
        {
            var slot = Frequency == "Monthly" ? StartsAt.AddMonths(i * Interval)
                : StartsAt.AddDays(i * Interval * (Frequency == "BiWeekly" ? 14 : 7));
            if (slot > UntilDate) yield break;
            yield return slot;
        }
    }
}

public sealed class ReviewReply : BaseEntity
{
    public Guid BusinessId { get; init; }
    public Guid ReviewId { get; init; }
    public Guid CreatedBy { get; init; }
    public string Text { get; set; } = "";
}

public sealed class Referral : BaseEntity
{
    public Guid BusinessId { get; init; }
    public Guid InviterId { get; init; }
    public Guid InviteeId { get; init; }
    public string Code { get; init; } = "";
    public string Reward { get; init; } = "";
}

public sealed class CalendarChange : BaseEntity
{
    public Guid BusinessId { get; init; }
    public Guid? EmployeeId { get; init; }
    public DateTime FromLocal { get; init; }
    public DateTime UntilLocal { get; init; }
    public bool Processed { get; set; }
}

public sealed class ReleasedSlot : BaseEntity
{
    public Guid BusinessId { get; init; }
    public Guid ServiceId { get; init; }
    public Guid EmployeeId { get; init; }
    public DateTime SlotStart { get; init; }
    public int Offers { get; set; }
    public bool Closed { get; set; }
}

public sealed class FeatureTrial : BaseEntity
{
    public Guid BusinessId { get; init; }
    public Guid FeatureId { get; init; }
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; set; }
    public int? Quota { get; init; }
    public int Used { get; set; }
    public DateTime? RemindedAt { get; set; }
    public bool Active(DateTime now) => !IsDeleted && StartsAt <= now && now < EndsAt;
}

public sealed class PhoneOptOut : BaseEntity
{
    public Guid BusinessId { get; init; }
    public string Channel { get; init; } = "";
    public string PhoneHash { get; init; } = "";
}

public sealed class MessageLog : BaseEntity
{
    public DateTime? SlotDate { get; init; }
    public string? Payload { get; set; }
    public Guid? TrialId { get; set; }
    public Guid? RecipientId { get; init; }
    public int Attempts { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? UsagePeriod { get; init; }
    public bool Released { get; set; }
    public bool Marketing { get; init; }
    public DateTime? ValidUntil { get; init; }
    public Guid BusinessId { get; init; }
    public Guid? AppointmentId { get; init; }
    public string Channel { get; init; } = "";
    public string To { get; init; } = "";
    public string? ConsentSource { get; init; }
    public string Template { get; init; } = "";
    public string Status { get; set; } = "";
    public string? ProviderId { get; set; }
    public string? Error { get; set; }
    public DateTime? SentAt { get; set; }
    public decimal Cost { get; set; }
}

public sealed class MessageTemplate : BaseEntity
{
    public Guid BusinessId { get; init; }
    public string Channel { get; init; } = "";
    public string Name { get; init; } = "";
    public string Text { get; set; } = "";
}

public sealed class RebookProposal : BaseEntity
{
    public Guid AppointmentId { get; init; }
    public Guid BusinessId { get; init; }
    public Guid CustomerId { get; init; }
    public DateTime ProposedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
    public Guid? AcceptedAppointmentId { get; set; }
    public DateTime? NotifiedAt { get; set; }
}

public sealed class ConfirmationToken : BaseEntity
{
    public Guid AppointmentId { get; init; }
    public string Hash { get; init; } = "";
    public DateTime ExpiresAt { get; init; }
    public DateTime? UsedAt { get; private set; }
    public bool Redeem(DateTime now)
    {
        if (now >= ExpiresAt || UsedAt.HasValue) return false;
        UsedAt = now;
        return true;
    }
}
