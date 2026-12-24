using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// BackOffice API istemci anahtarları. Özet (KeyHash) benzersizdir; istek
    /// başına doğrulama bu indeks üzerinden yapılır.
    /// </summary>
    public class ApiClientConfiguration : BaseConfiguration<ApiClient>
    {
        public override void Configure(EntityTypeBuilder<ApiClient> builder)
        {
            base.Configure(builder);

            builder.ToTable("ApiClients");

            builder.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(ApiClient.MaxNameLength);

            builder.Property(x => x.KeyHash)
                .IsRequired()
                .HasMaxLength(64)
                .IsFixedLength();

            builder.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.LastUsedAtUtc)
                .IsRequired(false);

            builder.HasIndex(x => x.KeyHash)
                .IsUnique()
                .HasDatabaseName("UX_ApiClients_KeyHash");

            builder.HasIndex(x => x.Name)
                .IsUnique()
                .HasDatabaseName("UX_ApiClients_Name");
        }
    }
}
