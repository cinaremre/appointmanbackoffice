using Rezervise.Domain.Entities;
using Rezervise.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    public class BusinessSpecialClosureConfiguration : BaseConfiguration<BusinessSpecialClosure>
    {
        public override void Configure(EntityTypeBuilder<BusinessSpecialClosure> builder)
        {
            base.Configure(builder);

            builder.ToTable("BusinessSpecialClosures");

            builder.Property(x => x.BusinessId)
                .IsRequired();

            builder.Property(x => x.StartDate)
                .IsRequired();

            builder.Property(x => x.EndDate)
                .IsRequired();

            builder.Property(x => x.IsFullDay)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.StartTime)
                .HasConversion(TimeSpanTicksConverter.Instance)
                .IsRequired(false);

            builder.Property(x => x.EndTime)
                .HasConversion(TimeSpanTicksConverter.Instance)
                .IsRequired(false);

            builder.Property(x => x.Reason)
                .IsRequired(false)
                .HasMaxLength(500);

            builder.HasOne(x => x.Business)
                .WithMany(x => x.SpecialClosures)
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(x => new { x.BusinessId, x.StartDate, x.EndDate });
        }
    }
}
