using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// Platform özellik tanımı. Kod benzersizdir; plan ve override kayıtları
    /// bu tanıma bağlanır.
    /// </summary>
    public class FeatureDefinitionConfiguration : BaseConfiguration<FeatureDefinition>
    {
        public override void Configure(EntityTypeBuilder<FeatureDefinition> builder)
        {
            base.Configure(builder);

            builder.ToTable("FeatureDefinitions");

            builder.Property(x => x.Code)
                .IsRequired()
                .HasMaxLength(64);

            builder.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Description)
                .IsRequired(false)
                .HasMaxLength(500);

            builder.Property(x => x.Kind)
                .IsRequired()
                .HasConversion<int>()
                .HasDefaultValue(Rezervise.Domain.Enums.FeatureKind.Core);

            builder.Property(x => x.Unit)
                .IsRequired()
                .HasConversion<int>()
                .HasDefaultValue(Rezervise.Domain.Enums.FeatureUnit.None);

            builder.Property(x => x.IsConfigurable)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.DefaultQuota)
                .IsRequired(false);

            builder.Property(x => x.SortOrder)
                .IsRequired()
                .HasDefaultValue(0);

            builder.Property(x => x.Icon)
                .IsRequired(false)
                .HasMaxLength(100);

            builder.Property(x => x.GroupName)
                .IsRequired(false)
                .HasMaxLength(50);

            builder.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            builder.HasIndex(x => x.Code)
                .IsUnique()
                .HasDatabaseName("UX_FeatureDefinitions_Code");
        }
    }
}
