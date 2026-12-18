using Comments.Application.Attachments.Processing;

namespace Comments.Worker;

public sealed class Worker(
    IServiceScopeFactory scopeFactory,
    ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Attachment processing worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processed = await ProcessNextAsync(
                    stoppingToken);

                if (!processed)
                {
                    await Task.Delay(
                        AttachmentProcessingPolicy.PollingInterval,
                        stoppingToken);
                }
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
                    "Attachment processing iteration failed.");

                try
                {
                    await Task.Delay(
                        AttachmentProcessingPolicy.ErrorDelay,
                        stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        logger.LogInformation(
            "Attachment processing worker stopped.");
    }

    private async Task<bool> ProcessNextAsync(
        CancellationToken cancellationToken)
    {
        await using var scope =
            scopeFactory.CreateAsyncScope();

        var claimHandler = scope.ServiceProvider
            .GetRequiredService<AttachmentClaimHandler>();

        var attachment = await claimHandler.ClaimAsync(
            cancellationToken);

        if (attachment is null)
        {
            return false;
        }

        var processingHandler = scope.ServiceProvider
            .GetRequiredService<AttachmentProcessingHandler>();

        await processingHandler.HandleAsync(
            attachment,
            cancellationToken);

        return true;
    }
}
