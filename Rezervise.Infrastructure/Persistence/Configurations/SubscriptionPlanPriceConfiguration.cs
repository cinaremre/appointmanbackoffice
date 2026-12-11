using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// Abonelik plan fiyatı. Aynı plan + dönem + başlangıç tarihi benzersizdir;
    /// tarih aralığı çakışması ayrıca uygulama servisinde engellenir.
    /// </summary>
    public class SubscriptionPlanPriceConfiguration : BaseConfiguration<SubscriptionPlanPrice>
    {
        public override void Configure(EntityTypeBuilder<SubscriptionPlanPrice> builder)
        {
            base.Configure(builder);

            builder.ToTable("SubscriptionPlanPrices");

            builder.Property(x => x.PlanId).IsRequired();

            builder.Property(x => x.BillingPeriod)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(x => x.NetAmount)
                .IsRequired()
                .HasPrecision(18, 2);

            builder.Property(x => x.VatRate)
                .IsRequired()
                .HasPrecision(5, 2);

            builder.Property(x => x.GrossAmount)
                .IsRequired()
                .HasPrecision(18, 2);

            builder.Property(x => x.Currency)
                .IsRequired()
                .HasMaxLength(3);

            builder.Property(x => x.ValidFrom).IsRequired();
            builder.Property(x => x.ValidTo).IsRequired(false);

            builder.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            builder.HasOne<SubscriptionPlan>()
                .WithMany()
                .HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.PlanId, x.BillingPeriod, x.ValidFrom })
                .IsUnique()
                .HasDatabaseName("UX_SubscriptionPlanPrices_Plan_Period_ValidFrom");

            builder.HasIndex(x => new { x.PlanId, x.BillingPeriod, x.IsActive })
                .HasDatabaseName("IX_SubscriptionPlanPrices_Plan_Period_Active");
        }
    }
}
