using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>Abonelik ödemeleri ve fatura kuyruğu.</summary>
    public class SubscriptionPaymentConfiguration : BaseConfiguration<SubscriptionPayment>
    {
        public override void Configure(EntityTypeBuilder<SubscriptionPayment> builder)
        {
            base.Configure(builder);

            builder.ToTable("SubscriptionPayments");

            builder.Property(x => x.BusinessId).IsRequired();
            builder.Property(x => x.SubscriptionId).IsRequired();
            builder.Property(x => x.PlanPriceId).IsRequired(false);

            builder.Property(x => x.NetAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.VatRate).IsRequired().HasPrecision(5, 2);
            builder.Property(x => x.VatAmount).IsRequired().HasPrecision(18, 2);
            builder.Property(x => x.GrossAmount).IsRequired().HasPrecision(18, 2);

            builder.Property(x => x.Currency).IsRequired().HasMaxLength(3);

            builder.Property(x => x.BillingPeriod)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(x => x.PeriodStart).IsRequired();
            builder.Property(x => x.PeriodEnd).IsRequired();

            builder.Property(x => x.Status)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(x => x.Provider).IsRequired().HasMaxLength(50);
            builder.Property(x => x.ProviderTransactionId).HasMaxLength(100);
            builder.Property(x => x.FailureReason).HasMaxLength(500);

            builder.Property(x => x.InvoiceStatus)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(x => x.InvoiceNumber).HasMaxLength(50);

            builder.HasOne<BusinessSubscription>()
                .WithMany()
                .HasForeignKey(x => x.SubscriptionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Business>()
                .WithMany()
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.BusinessId, x.PaidAt })
                .HasDatabaseName("IX_SubscriptionPayments_BusinessId_PaidAt");

            builder.HasIndex(x => x.SubscriptionId)
                .HasDatabaseName("IX_SubscriptionPayments_SubscriptionId");

            builder.HasIndex(x => new { x.Status, x.InvoiceStatus })
                .HasDatabaseName("IX_SubscriptionPayments_Status_InvoiceStatus");
        }
    }
}
