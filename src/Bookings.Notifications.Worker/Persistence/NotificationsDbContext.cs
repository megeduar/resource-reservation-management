using Microsoft.EntityFrameworkCore;

namespace Bookings.Notifications.Worker.Persistence;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public const string Schema = "notifications";
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var notification = modelBuilder.Entity<Notification>();
        notification.ToTable("notifications", Schema);
        notification.HasKey(row => row.EventId);
        notification.Property(row => row.EventId).HasColumnName("event_id").ValueGeneratedNever();
        notification.Property(row => row.BookingId).HasColumnName("booking_id");
        notification.Property(row => row.EventType).HasColumnName("event_type").HasMaxLength(100);
        notification.Property(row => row.CustomerEmail).HasColumnName("customer_email");
        notification.Property(row => row.CorrelationId).HasColumnName("correlation_id");
        notification.Property(row => row.OccurredAtUtc).HasColumnName("occurred_at_utc");
        notification.Property(row => row.ProcessedAtUtc).HasColumnName("processed_at_utc");
        notification.Property(row => row.Payload).HasColumnName("payload").HasColumnType("jsonb");
    }
}
