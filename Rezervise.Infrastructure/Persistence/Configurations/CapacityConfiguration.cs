using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rezervise.Domain.Entities;

namespace Rezervise.Infrastructure.Persistence.Configurations;

public sealed class PriceRuleConfiguration : BaseConfiguration<PriceRule>
{
    public override void Configure(EntityTypeBuilder<PriceRule> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId });
        builder.Property(x => x.DiscountValue).HasPrecision(18, 2);
    }
}

public sealed class ResourceConfiguration : BaseConfiguration<Resource>
{
    public override void Configure(EntityTypeBuilder<Resource> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId });
    }
}

public sealed class ServiceResourceConfiguration : BaseConfiguration<ServiceResource>
{
    public override void Configure(EntityTypeBuilder<ServiceResource> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.ServiceId, x.ResourceId }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public sealed class AppointmentResourceConfiguration : BaseConfiguration<AppointmentResource>
{
    public override void Configure(EntityTypeBuilder<AppointmentResource> builder)
    {
        base.Configure(builder);
        builder.HasOne<Appointment>().WithMany(x => x.ResourceAssignments).HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ResourceId, x.AppointmentId }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public sealed class WalkInEntryConfiguration : BaseConfiguration<WalkInEntry>
{
    public override void Configure(EntityTypeBuilder<WalkInEntry> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId, x.Status });
    }
}

public sealed class RecurringAppointmentSeriesConfiguration : BaseConfiguration<RecurringAppointmentSeries>
{
    public override void Configure(EntityTypeBuilder<RecurringAppointmentSeries> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId, x.CreatedBy, x.RequestKey }).IsUnique().HasFilter("[IsDeleted] = 0 AND [RequestKey] IS NOT NULL");
    }
}

public sealed class ReviewReplyConfiguration : BaseConfiguration<ReviewReply>
{
    public override void Configure(EntityTypeBuilder<ReviewReply> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.ReviewId }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public sealed class CalendarChangeConfiguration : BaseConfiguration<CalendarChange>
{
    public override void Configure(EntityTypeBuilder<CalendarChange> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.Processed, x.FromLocal });
    }
}

public sealed class ReleasedSlotConfiguration : BaseConfiguration<ReleasedSlot>
{
    public override void Configure(EntityTypeBuilder<ReleasedSlot> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId, x.Closed, x.SlotStart });
    }
}

public sealed class FeatureTrialConfiguration : BaseConfiguration<FeatureTrial>
{
    public override void Configure(EntityTypeBuilder<FeatureTrial> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId, x.FeatureId }).IsUnique();
        builder.HasIndex(x => x.EndsAt);
    }
}

public sealed class PhoneOptOutConfiguration : BaseConfiguration<PhoneOptOut>
{
    public override void Configure(EntityTypeBuilder<PhoneOptOut> builder)
    {
        base.Configure(builder);
        builder.Property(x => x.Channel).HasMaxLength(16);
        builder.Property(x => x.PhoneHash).HasMaxLength(64);
        builder.HasIndex(x => new { x.BusinessId, x.Channel, x.PhoneHash }).IsUnique();
    }
}

public sealed class MessageLogConfiguration : BaseConfiguration<MessageLog>
{
    public override void Configure(EntityTypeBuilder<MessageLog> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId, x.AppointmentId, x.Channel, x.Template, x.SlotDate }).IsUnique().HasFilter("[IsDeleted] = 0 AND [AppointmentId] IS NOT NULL");
        builder.Property(x => x.Cost).HasPrecision(18, 4);
        builder.Property(x => x.Status).HasMaxLength(30);
        builder.Property(x => x.ProviderId).HasMaxLength(256);
        builder.HasIndex(x => new { x.Status, x.DueAt });
        builder.HasIndex(x => x.ProviderId);
    }
}

public sealed class MessageTemplateConfiguration : BaseConfiguration<MessageTemplate>
{
    public override void Configure(EntityTypeBuilder<MessageTemplate> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId, x.Channel, x.Name }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public sealed class RebookProposalConfiguration : BaseConfiguration<RebookProposal>
{
    public override void Configure(EntityTypeBuilder<RebookProposal> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => x.AppointmentId).IsUnique();
        builder.HasIndex(x => new { x.BusinessId, x.CustomerId, x.ExpiresAt });
    }
}

public sealed class ConfirmationTokenConfiguration : BaseConfiguration<ConfirmationToken>
{
    public override void Configure(EntityTypeBuilder<ConfirmationToken> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.Hash }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

public sealed class ReferralConfiguration : BaseConfiguration<Referral>
{
    public override void Configure(EntityTypeBuilder<Referral> builder)
    {
        base.Configure(builder);
        builder.HasIndex(x => new { x.BusinessId, x.InviteeId }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}
