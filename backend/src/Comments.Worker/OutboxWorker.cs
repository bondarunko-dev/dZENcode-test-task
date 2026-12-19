using Comments.Infrastructure.Persistence.Outbox;

namespace Comments.Worker;

public sealed class OutboxWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Outbox worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = TimeSpan.Zero;

            try
            {
                var result = await ProcessNextAsync(
                    stoppingToken);

                delay = result switch
                {
                    OutboxProcessingResult.NoMessage =>
                        OutboxProcessingPolicy.PollingInterval,

                    OutboxProcessingResult.RetryScheduled =>
                        OutboxProcessingPolicy.ErrorDelay,

                    OutboxProcessingResult.ConcurrencyConflict =>
                        OutboxProcessingPolicy.PollingInterval,

                    _ => TimeSpan.Zero
                };
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Outbox processing iteration failed.");

                delay = OutboxProcessingPolicy.ErrorDelay;
            }

            if (delay > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        logger.LogInformation(
            "Outbox worker stopped.");
    }

    private async Task<OutboxProcessingResult> ProcessNextAsync(
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var processor = scope.ServiceProvider
            .GetRequiredService<OutboxProcessor>();

        return await processor.ProcessNextAsync(
            cancellationToken);
    }
}
