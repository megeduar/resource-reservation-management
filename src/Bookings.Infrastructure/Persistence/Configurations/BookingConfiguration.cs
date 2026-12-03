using Bookings.Domain.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bookings.Infrastructure.Persistence.Configurations;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public const string OverlapConstraint = "ex_bookings_confirmed_resource_range";

    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("bookings", table =>
        {
            table.HasCheckConstraint("ck_bookings_dates", "\"start\" < \"end\"");
            table.HasCheckConstraint("ck_bookings_customer_name", "char_length(btrim(customer_name)) BETWEEN 1 AND 100");
        });
        builder.HasKey(booking => booking.Id);
        builder.Property(booking => booking.Id).HasColumnName("id")
            .HasConversion(id => id.Value, value => new BookingId(value)).ValueGeneratedNever();
        builder.Property(booking => booking.ResourceId).HasColumnName("resource_id")
            .HasConversion(id => id.Value, value => new ResourceId(value)).IsRequired();
        builder.Property(booking => booking.Status).HasColumnName("status")
            .HasConversion<string>().HasMaxLength(16);
        builder.Property(booking => booking.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.Property(booking => booking.ConfirmedAtUtc).HasColumnName("confirmed_at_utc");
        builder.Property(booking => booking.CancelledAtUtc).HasColumnName("cancelled_at_utc");
        builder.Property(booking => booking.CancellationReason).HasColumnName("cancellation_reason");
        builder.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();
        builder.Ignore(booking => booking.DomainEvents);

        builder.ComplexProperty(booking => booking.Customer, customer =>
        {
            customer.Property(value => value.Name).HasColumnName("customer_name").HasMaxLength(100).IsRequired();
            customer.Property(value => value.Email).HasColumnName("customer_email")
                .HasConversion(email => email.Value, value => new Email(value)).IsRequired();
        });

        builder.ComplexProperty(booking => booking.Range, range =>
        {
            range.Property(value => value.Start).HasColumnName("start");
            range.Property(value => value.End).HasColumnName("end");
        });
        builder.HasIndex(booking => new { booking.ResourceId, booking.Status });
    }
}
