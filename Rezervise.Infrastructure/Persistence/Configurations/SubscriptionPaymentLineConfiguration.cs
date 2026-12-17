using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// Abonelik ödemesinin alt kalemleri (plan, add-on, orantılı fark, indirim).
    /// </summary>
    public class SubscriptionPaymentLineConfiguration : BaseConfiguration<SubscriptionPaymentLine>
    {
        public override void Configure(EntityTypeBuilder<SubscriptionPaymentLine> builder)
        {
            base.Configure(builder);

            builder.ToTable("SubscriptionPaymentLines");

            builder.Property(x => x.PaymentId).IsRequired();
            builder.Property(x => x.LineType).IsRequired().HasConversion<int>();
            builder.Property(x => x.FeatureId).IsRequired(false);
            builder.Property(x => x.BusinessFeatureAddOnId).IsRequired(false);
            builder.Property(x => x.Description).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Quantity).IsRequired().HasDefaultValue(1);
            builder.Property(x => x.UnitNetAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.NetAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.VatRate).IsRequired().HasPrecision(5, 2);
            builder.Property(x => x.VatAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.GrossAmount).IsRequired().HasPrecision(18, 2);

            builder.HasOne(x => x.Payment)
                .WithMany()
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne<Domain.Entities.FeatureDefinition>()
                .WithMany()
                .HasForeignKey(x => x.FeatureId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Domain.Entities.BusinessFeatureAddOn>()
                .WithMany()
                .HasForeignKey(x => x.BusinessFeatureAddOnId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => x.PaymentId)
                .HasDatabaseName("IX_SubscriptionPaymentLines_PaymentId");

            builder.HasIndex(x => x.FeatureId)
                .HasDatabaseName("IX_SubscriptionPaymentLines_FeatureId");
        }
    }
}
