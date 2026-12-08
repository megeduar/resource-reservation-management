using Bookings.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Bookings.Infrastructure.Messaging.Outbox;

public sealed class OutboxProcessor(
    BookingsDbContext context,
    IMessagePublisher publisher,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger)
{
    public const int BatchSize = 20;
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var messages = await context.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM booking.outbox_messages
            WHERE processed_at_utc IS NULL
              AND (next_attempt_at_utc IS NULL OR next_attempt_at_utc <= {now})
            ORDER BY occurred_at_utc, id
            LIMIT {BatchSize}
            FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                await publisher.PublishAsync(message, cancellationToken);
                message.MarkProcessed(timeProvider.GetUtcNow());
                logger.LogInformation("Published {EventType} {EventId} with correlation {CorrelationId}",
                    message.Type, message.Id, message.CorrelationId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                message.RecordFailure(exception, timeProvider.GetUtcNow());
                logger.LogWarning(exception, "Outbox retry {Attempt} for {EventId} with correlation {CorrelationId}",
                    message.Attempts, message.Id, message.CorrelationId);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return messages.Count;
    }
}
