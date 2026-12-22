using Rezervise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rezervise.Infrastructure.Persistence.Configurations
{
    /// <summary>
    /// Push kalıcı kuyruğu (outbox). Gönderim worker'ı bekleyen kayıtları
    /// Status + NextAttemptAtUtc indeksiyle bulur.
    /// </summary>
    public class PushNotificationConfiguration : BaseConfiguration<PushNotification>
    {
        public override void Configure(EntityTypeBuilder<PushNotification> builder)
        {
            base.Configure(builder);

            builder.ToTable("PushNotifications");

            builder.Property(x => x.UserId)
                .IsRequired();

            builder.Property(x => x.Token)
                .IsRequired()
                .HasMaxLength(PushNotification.MaxTokenLength);

            builder.Property(x => x.Title)
                .IsRequired()
                .HasMaxLength(PushNotification.MaxTitleLength);

            builder.Property(x => x.Body)
                .IsRequired()
                .HasMaxLength(PushNotification.MaxBodyLength);

            builder.Property(x => x.DataJson)
                .IsRequired(false)
                .HasMaxLength(PushNotification.MaxDataLength);

            builder.Property(x => x.Status)
                .IsRequired()
                .HasMaxLength(20);

            builder.Property(x => x.Attempts)
                .IsRequired()
                .HasDefaultValue(0);

            builder.Property(x => x.NextAttemptAtUtc)
                .IsRequired();

            builder.Property(x => x.LockedUntilUtc)
                .IsRequired(false);

            builder.Property(x => x.LastError)
                .IsRequired(false)
                .HasMaxLength(1000);

            builder.Property(x => x.ProviderMessageId)
                .IsRequired(false)
                .HasMaxLength(200);

            builder.Property(x => x.SentAtUtc)
                .IsRequired(false);

            builder.HasIndex(x => new { x.Status, x.NextAttemptAtUtc })
                .HasDatabaseName("IX_PushNotifications_Status_NextAttemptAtUtc");

            builder.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_PushNotifications_UserId");
        }
    }
}
