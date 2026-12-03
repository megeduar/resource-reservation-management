using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Bookings.Infrastructure.Persistence;

public sealed class BookingsDbContextFactory : IDesignTimeDbContextFactory<BookingsDbContext>
{
    public BookingsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Bookings")
            ?? "Host=localhost;Port=5433;Database=bookings;Username=bookings;Password=bookings";
        return new BookingsDbContext(new DbContextOptionsBuilder<BookingsDbContext>()
            .UseNpgsql(connectionString).Options);
    }
}
