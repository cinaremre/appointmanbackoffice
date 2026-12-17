using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// İşletmenin satın aldığı eklenti aboneliği. Aynı işletme + özellik için
    /// tek Active/Scheduled kayıt bulunabilir (filtreli benzersiz indeks).
    /// </summary>
    public class BusinessFeatureAddOnConfiguration : BaseConfiguration<BusinessFeatureAddOn>
    {
        public override void Configure(EntityTypeBuilder<BusinessFeatureAddOn> builder)
        {
            base.Configure(builder);

            builder.ToTable("BusinessFeatureAddOns");

            builder.Property(x => x.BusinessId).IsRequired();
            builder.Property(x => x.FeatureId).IsRequired();
            builder.Property(x => x.FeaturePriceId).IsRequired();
            builder.Property(x => x.BillingPeriod).IsRequired().HasConversion<int>();
            builder.Property(x => x.Quantity).IsRequired().HasDefaultValue(1);

            builder.Property(x => x.UnitNetAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.VatRate).IsRequired().HasPrecision(5, 2);
            builder.Property(x => x.UnitGrossAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(3);

            builder.Property(x => x.StartsAt).IsRequired();
            builder.Property(x => x.EndsAt).IsRequired(false);
            builder.Property(x => x.CancelledAt).IsRequired(false);
            builder.Property(x => x.CancelAtPeriodEnd).IsRequired().HasDefaultValue(false);
            builder.Property(x => x.Status).IsRequired().HasConversion<int>();
            builder.Property(x => x.PurchasedBy).IsRequired();

            builder.HasOne(x => x.Feature)
                .WithMany()
                .HasForeignKey(x => x.FeatureId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.FeaturePrice)
                .WithMany()
                .HasForeignKey(x => x.FeaturePriceId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Domain.Entities.Business>()
                .WithMany()
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.BusinessId, x.FeatureId })
                .IsUnique()
                .HasFilter("[IsDeleted] = 0 AND [Status] IN (0, 1, 4)")
                .HasDatabaseName("UX_BusinessFeatureAddOns_Business_Feature_Active");

            builder.HasIndex(x => new { x.BusinessId, x.Status })
                .HasDatabaseName("IX_BusinessFeatureAddOns_BusinessId_Status");
        }
    }
}
