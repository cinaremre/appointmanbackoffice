using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>Trial uzatma denetim izi; append-only.</summary>
    public class SubscriptionTrialExtensionConfiguration : BaseConfiguration<SubscriptionTrialExtension>
    {
        public override void Configure(EntityTypeBuilder<SubscriptionTrialExtension> builder)
        {
            base.Configure(builder);

            builder.ToTable("SubscriptionTrialExtensions");

            builder.Property(x => x.SubscriptionId).IsRequired();
            builder.Property(x => x.BusinessId).IsRequired();
            builder.Property(x => x.PreviousTrialEndsAt).IsRequired();
            builder.Property(x => x.NewTrialEndsAt).IsRequired();
            builder.Property(x => x.ExtendedDays).IsRequired();
            builder.Property(x => x.Reason).IsRequired().HasMaxLength(1000);
            builder.Property(x => x.ExtendedByUserId).IsRequired();

            builder.HasOne<Business>()
                .WithMany()
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<BusinessSubscription>()
                .WithMany()
                .HasForeignKey(x => x.SubscriptionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => x.SubscriptionId)
                .HasDatabaseName("IX_SubscriptionTrialExtensions_SubscriptionId");
        }
    }
}
