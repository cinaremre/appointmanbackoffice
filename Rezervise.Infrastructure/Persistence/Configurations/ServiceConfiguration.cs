using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    public class ServiceConfiguration : BaseConfiguration<Service>
    {
        public override void Configure(EntityTypeBuilder<Service> builder)
        {
            base.Configure(builder);
            builder.Property(x => x.GroupCapacity).HasDefaultValue(1);

            builder.ToTable("Services");

            builder.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Description)
                .IsRequired(false)
                .HasMaxLength(500);

            // Fiyat opsiyoneldir: hizmet fiyat girilmeden tanımlanabilir.
            // EF'te Price/Currency iki nullable sütun olarak saklanır.
            builder.Ignore(x => x.Price);

            builder.Property(x => x.PriceAmount)
                .HasColumnName("Price")
                .HasPrecision(18, 2);

            builder.Property(x => x.PriceCurrency)
                .HasColumnName("Currency")
                .HasMaxLength(3);

            builder.Property(x => x.DurationInMinutes)
                .IsRequired();

            builder.Property(x => x.ServiceCategoryId)
                .IsRequired();

            builder.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.BusinessId)
                .IsRequired();

            builder.HasOne(x => x.Business)
                .WithMany(x => x.Services)
                .HasForeignKey(x => x.BusinessId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.ServiceCategory)
                .WithMany(x => x.Services)
                .HasForeignKey(x => x.ServiceCategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(x => x.Appointments)
                .WithOne(x => x.Service)
                .HasForeignKey(x => x.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => x.BusinessId);
            builder.HasIndex(x => x.ServiceCategoryId);
            builder.HasIndex(x => x.IsActive);
        }
    }
}