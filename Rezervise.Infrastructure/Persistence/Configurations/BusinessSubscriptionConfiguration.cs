using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// İşletmenin plana bağlanması. İşletme basına aktif abonelik benzersizdir;
    /// yeni atamada eskisi handler tarafından Expired yapılır.
    /// </summary>
    public class BusinessSubscriptionConfiguration : BaseConfiguration<BusinessSubscription>
    {
        public override void Configure(EntityTypeBuilder<BusinessSubscription> builder)
        {
            base.Configure(builder);

            builder.ToTable("BusinessSubscriptions");

            builder.Property(x => x.BusinessId)
                .IsRequired();

            builder.Property(x => x.PlanId)
                .IsRequired();

            builder.Property(x => x.StartAt)
                .IsRequired();

            builder.Property(x => x.EndAt)
                .IsRequired(false);

            builder.Property(x => x.Status)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(x => x.BillingPeriod)
                .IsRequired()
                .HasConversion<int>()
                .HasDefaultValue(EnumBillingPeriod.Monthly);

            builder.Property(x => x.PlanPriceId).IsRequired(false);

            builder.Property(x => x.LockedNetAmount).HasPrecision(18, 2);
            builder.Property(x => x.LockedVatRate).HasPrecision(5, 2);
            builder.Property(x => x.LockedGrossAmount).HasPrecision(18, 2);
            builder.Property(x => x.Currency).HasMaxLength(3);

            builder.Property(x => x.PriceLockedUntil).IsRequired(false);
            builder.Property(x => x.TrialStartedAt).IsRequired(false);
            builder.Property(x => x.TrialEndsAt).IsRequired(false);
            builder.Property(x => x.CurrentPeriodStart).IsRequired(false);
            builder.Property(x => x.CurrentPeriodEnd).IsRequired(false);

            builder.Property(x => x.AutoRenew)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.CancelledAt).IsRequired(false);
            builder.Property(x => x.CancelEffectiveAt).IsRequired(false);
            builder.Property(x => x.SuspendedAt).IsRequired(false);
            builder.Property(x => x.ResumedAt).IsRequired(false);

            builder.HasOne(x => x.Plan)
                .WithMany()
                .HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Business)
                .WithMany()
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.BusinessId, x.Status })
                .HasDatabaseName("IX_BusinessSubscriptions_BusinessId_Status");
        }
    }
}
