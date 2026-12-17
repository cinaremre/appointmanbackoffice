using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// İşletmenin opsiyonel özellik için operasyonel aç/kapat tercihi.
    /// (BusinessId, FeatureId) benzersizdir; soft delete yoktur.
    /// </summary>
    public class BusinessFeaturePreferenceConfiguration : BaseConfiguration<BusinessFeaturePreference>
    {
        public override void Configure(EntityTypeBuilder<BusinessFeaturePreference> builder)
        {
            base.Configure(builder);

            builder.ToTable("BusinessFeaturePreferences");

            builder.Property(x => x.BusinessId).IsRequired();
            builder.Property(x => x.FeatureId).IsRequired();
            builder.Property(x => x.IsEnabled).IsRequired();
            builder.Property(x => x.UpdatedBy).IsRequired();

            builder.HasOne(x => x.Feature)
                .WithMany()
                .HasForeignKey(x => x.FeatureId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Domain.Entities.Business>()
                .WithMany()
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.BusinessId, x.FeatureId })
                .IsUnique()
                .HasDatabaseName("UX_BusinessFeaturePreferences_BusinessId_FeatureId");
        }
    }
}
