using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>Otomatik ödeme talimatları.</summary>
    public class AutoPaymentMandateConfiguration : BaseConfiguration<AutoPaymentMandate>
    {
        public override void Configure(EntityTypeBuilder<AutoPaymentMandate> builder)
        {
            base.Configure(builder);

            builder.ToTable("AutoPaymentMandates");

            builder.Property(x => x.BusinessId).IsRequired();
            builder.Property(x => x.SubscriptionId).IsRequired(false);
            builder.Property(x => x.Provider).IsRequired().HasMaxLength(50);

            builder.Property(x => x.Status)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(x => x.ProviderReference).HasMaxLength(200);
            builder.Property(x => x.CreatedByUserId).IsRequired();
            builder.Property(x => x.CancelledByUserId).IsRequired(false);

            builder.HasOne<Business>()
                .WithMany()
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.BusinessId, x.Status })
                .HasDatabaseName("IX_AutoPaymentMandates_BusinessId_Status");
        }
    }
}
