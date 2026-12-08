using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.DomainEvents;
using Bookings.Domain.Common;
using Bookings.Infrastructure.Persistence.Configurations;
using Bookings.Infrastructure.Messaging.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Bookings.Infrastructure.Persistence;

internal sealed class UnitOfWork(BookingsDbContext context, IPublisher publisher, OutboxWakeup wakeup) : IUnitOfWork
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

            var hasNewMessages = context.ChangeTracker.Entries<OutboxMessage>()
                .Any(entry => entry.State == EntityState.Added);
            var result = await context.SaveChangesAsync(cancellationToken);
            foreach (var aggregate in aggregates)
            {
                aggregate.ClearDomainEvents();
            }

            // SaveChanges termina su transacción antes de despertar al publicador.
            // Si el llamador controla una transacción externa, el sondeo la recogerá tras su commit.
            if (hasNewMessages && context.Database.CurrentTransaction is null
                && System.Transactions.Transaction.Current is null)
                wakeup.Signal();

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
