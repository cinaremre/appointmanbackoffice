using Rezervise.Domain.Entities;
using Rezervise.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    public class EmployeeSpecialWorkingHourConfiguration : BaseConfiguration<EmployeeSpecialWorkingHour>
    {
        public override void Configure(EntityTypeBuilder<EmployeeSpecialWorkingHour> builder)
        {
            base.Configure(builder);

            builder.ToTable("EmployeeSpecialWorkingHours");

            builder.Property(x => x.EmployeeId)
                .IsRequired();

            builder.Property(x => x.Date)
                .IsRequired();

            builder.Property(x => x.StartTime)
                .HasConversion(TimeSpanTicksConverter.Instance)
                .IsRequired();

            builder.Property(x => x.EndTime)
                .HasConversion(TimeSpanTicksConverter.Instance)
                .IsRequired();

            builder.Property(x => x.BreakStartTime)
                .HasConversion(TimeSpanTicksConverter.Instance)
                .IsRequired(false);

            builder.Property(x => x.BreakEndTime)
                .HasConversion(TimeSpanTicksConverter.Instance)
                .IsRequired(false);

            builder.Property(x => x.IsClosed)
                .IsRequired()
                .HasDefaultValue(false);

            builder.HasOne(x => x.Employee)
                .WithMany()
                .HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(x => x.EmployeeId);
            builder.HasIndex(x => new { x.EmployeeId, x.Date });
        }
    }
}
