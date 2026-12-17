using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// Prim tahakkuku. Tahsilat tabanlı hesaplanır; Accrued -> Paid/Reversed
    /// yönünde tek yönlü durum değişimi yapılır.
    /// </summary>
    public class CommissionAccrualConfiguration : BaseConfiguration<CommissionAccrual>
    {
        public override void Configure(EntityTypeBuilder<CommissionAccrual> builder)
        {
            base.Configure(builder);

            builder.ToTable("CommissionAccruals");
            builder.HasIndex(x => new { x.BusinessId, x.AppointmentId }).IsUnique()
                .HasFilter("[AppointmentId] IS NOT NULL AND [IsDeleted] = 0 AND [Status] <> 2");

            builder.Property(x => x.BusinessId)
                .IsRequired();

            builder.Property(x => x.EmployeeId)
                .IsRequired();

            builder.Property(x => x.SaleLineId)
                .IsRequired(false);

            builder.Property(x => x.RuleId)
                .IsRequired();

            builder.Property(x => x.BaseAmount)
                .IsRequired()
                .HasPrecision(18, 2);

            builder.Property(x => x.CommissionAmount)
                .IsRequired()
                .HasPrecision(18, 2);

            builder.Property(x => x.Status)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(x => x.CalculatedAt)
                .IsRequired();

            builder.HasIndex(x => x.BusinessId)
                .HasDatabaseName("IX_CommissionAccruals_BusinessId");

            builder.HasIndex(x => x.EmployeeId)
                .HasDatabaseName("IX_CommissionAccruals_EmployeeId");

            builder.HasIndex(x => x.SaleLineId)
                .HasDatabaseName("IX_CommissionAccruals_SaleLineId");
        }
    }
}
