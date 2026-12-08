using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bookings.Infrastructure.Messaging.Outbox;

internal sealed class OutboxBackgroundService(
    IServiceScopeFactory scopeFactory, OutboxWakeup wakeup,
    IOptions<OutboxOptions> options, ILogger<OutboxBackgroundService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                int count;
                do
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    count = await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(stoppingToken);
                } while (count == OutboxProcessor.BatchSize && !stoppingToken.IsCancellationRequested);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Outbox processing failed; the next poll will retry.");
            }

            try { await wakeup.WaitAsync(TimeSpan.FromSeconds(options.Value.RecoveryIntervalSeconds), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
