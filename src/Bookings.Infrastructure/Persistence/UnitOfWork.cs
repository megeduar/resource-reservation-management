using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.DomainEvents;
using Bookings.Domain.Common;
using Bookings.Infrastructure.Persistence.Configurations;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Bookings.Infrastructure.Persistence;

internal sealed class UnitOfWork(BookingsDbContext context, IPublisher publisher) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var aggregates = context.ChangeTracker.Entries<IAggregateRoot>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count != 0)
            .ToArray();

        try
        {
            foreach (var domainEvent in aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToArray())
            {
                var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());
                var notification = (INotification)Activator.CreateInstance(notificationType, domainEvent)!;
                await publisher.Publish(notification, cancellationToken);
            }

            var result = await context.SaveChangesAsync(cancellationToken);
            foreach (var aggregate in aggregates)
            {
                aggregate.ClearDomainEvents();
            }

            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            context.ChangeTracker.Clear();
            throw new DomainException("booking.concurrent_update", "The booking was changed by another request.");
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ExclusionViolation,
                ConstraintName: BookingConfiguration.OverlapConstraint
            })
        {
            context.ChangeTracker.Clear();
            throw new DomainException("booking.overlap", "The resource already has an overlapping confirmed booking.");
        }
        catch
        {
            context.ChangeTracker.Clear();
            throw;
        }
    }
}
