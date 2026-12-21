using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>Platform başına mobil uygulama sürüm kuralları.</summary>
    public class AppUpdatePolicyConfiguration : BaseConfiguration<AppUpdatePolicy>
    {
        public override void Configure(EntityTypeBuilder<AppUpdatePolicy> builder)
        {
            base.Configure(builder);

            builder.ToTable("AppUpdatePolicies");

            builder.Property(x => x.Platform).IsRequired().HasMaxLength(AppUpdatePolicy.MaxPlatformLength);
            builder.Property(x => x.MinVersion).IsRequired().HasMaxLength(AppUpdatePolicy.MaxVersionLength);
            builder.Property(x => x.LatestVersion).IsRequired().HasMaxLength(AppUpdatePolicy.MaxVersionLength);
            builder.Property(x => x.StoreUrl).IsRequired().HasMaxLength(AppUpdatePolicy.MaxStoreUrlLength);
            builder.Property(x => x.ForceMessage).IsRequired().HasMaxLength(AppUpdatePolicy.MaxMessageLength);
            builder.Property(x => x.OptionalMessage).IsRequired().HasMaxLength(AppUpdatePolicy.MaxMessageLength);
            builder.Property(x => x.IsActive).IsRequired();

            builder.HasIndex(x => x.Platform)
                .IsUnique()
                .HasDatabaseName("UX_AppUpdatePolicies_Platform");
        }
    }
}
