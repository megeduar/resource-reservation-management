using Bookings.Infrastructure.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bookings.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(message => message.OccurredAtUtc).HasColumnName("occurred_at_utc");
        builder.Property(message => message.CorrelationId).HasColumnName("correlation_id").IsRequired();
        builder.Property(message => message.TraceParent).HasColumnName("trace_parent").HasMaxLength(55);
        builder.Property(message => message.TraceState).HasColumnName("trace_state").HasMaxLength(512);
        builder.Property(message => message.Type).HasColumnName("type").IsRequired();
        builder.Property(message => message.RoutingKey).HasColumnName("routing_key").IsRequired();
        builder.Property(message => message.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(message => message.ProcessedAtUtc).HasColumnName("processed_at_utc");
        builder.Property(message => message.Attempts).HasColumnName("attempts");
        builder.Property(message => message.NextAttemptAtUtc).HasColumnName("next_attempt_at_utc");
        builder.Property(message => message.LastError).HasColumnName("last_error").HasMaxLength(4000);
        builder.HasIndex(message => new { message.NextAttemptAtUtc, message.OccurredAtUtc })
            .HasFilter("processed_at_utc IS NULL");
    }
}
