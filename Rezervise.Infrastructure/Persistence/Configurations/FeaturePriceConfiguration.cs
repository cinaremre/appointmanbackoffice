using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// Eklenti fiyat geçmişi. SubscriptionPlanPrice deseninin aynısıdır;
    /// (FeatureId, BillingPeriod, ValidFrom) benzersizdir, geçmiş silinmez.
    /// </summary>
    public class FeaturePriceConfiguration : BaseConfiguration<FeaturePrice>
    {
        public override void Configure(EntityTypeBuilder<FeaturePrice> builder)
        {
            base.Configure(builder);

            builder.ToTable("FeaturePrices");

            builder.Property(x => x.FeatureId).IsRequired();
            builder.Property(x => x.BillingPeriod)
                .IsRequired()
                .HasConversion<int>();
            builder.Property(x => x.NetAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.VatRate).IsRequired().HasPrecision(5, 2);
            builder.Property(x => x.GrossAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(3);
            builder.Property(x => x.ValidFrom).IsRequired();
            builder.Property(x => x.ValidTo).IsRequired(false);
            builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);

            builder.HasOne(x => x.Feature)
                .WithMany()
                .HasForeignKey(x => x.FeatureId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.FeatureId, x.BillingPeriod, x.ValidFrom })
                .IsUnique()
                .HasDatabaseName("UX_FeaturePrices_FeatureId_BillingPeriod_ValidFrom");
        }
    }
}
