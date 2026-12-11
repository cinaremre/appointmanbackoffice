using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>Anahtar/değer sistem ayarları.</summary>
    public class SystemSettingConfiguration : BaseConfiguration<SystemSetting>
    {
        public override void Configure(EntityTypeBuilder<SystemSetting> builder)
        {
            base.Configure(builder);

            builder.ToTable("SystemSettings");

            builder.Property(x => x.Key).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Value).IsRequired().HasMaxLength(500);
            builder.Property(x => x.Description).HasMaxLength(500);

            builder.HasIndex(x => x.Key)
                .IsUnique()
                .HasDatabaseName("UX_SystemSettings_Key");
        }
    }
}
