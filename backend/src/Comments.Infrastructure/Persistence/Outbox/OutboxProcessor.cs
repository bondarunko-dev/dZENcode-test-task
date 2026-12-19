using System.Text;
using Comments.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Comments.Infrastructure.Persistence.Outbox;

public sealed class OutboxProcessor(
    CommentsDbContext dbContext,
    IIntegrationEventPublisher publisher,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger)
{
    private const int MaxRoutingKeyBytes = 255;

    public async Task<OutboxProcessingResult> ProcessNextAsync(
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var message = await dbContext.OutboxMessages
            .Where(message =>
                message.ProcessedAt == null &&
                message.FailedAt == null &&
                message.NextAttemptAt <= utcNow)
            .OrderBy(message => message.NextAttemptAt)
            .ThenBy(message => message.CreatedAt)
            .ThenBy(message => message.SequenceNumber)
            .FirstOrDefaultAsync(cancellationToken);

        if (message is null)
        {
            return OutboxProcessingResult.NoMessage;
        }

        if (!IsValidRoutingKey(message.Type))
        {
            message.RegisterFailure(
                "Invalid RabbitMQ routing key.",
                GetCurrentTime(message),
                nextAttemptAt: null);

            logger.LogError(
                "Outbox message {MessageId} has an invalid routing key.",
                message.Id);

            return await SaveOutcomeAsync(
                message,
                OutboxProcessingResult.PermanentlyFailed,
                cancellationToken);
        }

        try
        {
            await publisher.PublishAsync(
                message.Id,
                message.Type,
                message.Payload,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var failedAt = GetCurrentTime(message);

            var retryDelay =
                OutboxProcessingPolicy.GetRetryDelay(
                    message.RetryCount);

            var nextAttemptAt = failedAt.Add(retryDelay);

            var errorMessage =
                string.IsNullOrWhiteSpace(exception.Message)
                    ? exception.GetType().Name
                    : exception.Message;

            message.RegisterFailure(
                errorMessage,
                failedAt,
                nextAttemptAt);

            logger.LogWarning(
                exception,
                "Outbox message {MessageId} failed. Retry {RetryCount} scheduled at {NextAttemptAt}.",
                message.Id,
                message.RetryCount,
                message.NextAttemptAt);

            return await SaveOutcomeAsync(
                message,
                OutboxProcessingResult.RetryScheduled,
                cancellationToken);
        }

        message.MarkProcessed(GetCurrentTime(message));

        var result = await SaveOutcomeAsync(
            message,
            OutboxProcessingResult.Published,
            cancellationToken);

        if (result == OutboxProcessingResult.Published)
        {
            logger.LogDebug(
                "Outbox message {MessageId} processed.",
                message.Id);
        }

        return result;
    }

    private async Task<OutboxProcessingResult> SaveOutcomeAsync(
        OutboxMessage message,
        OutboxProcessingResult result,
        CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            return result;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            logger.LogWarning(
                exception,
                "Concurrent update detected for outbox message {MessageId}.",
                message.Id);

            return OutboxProcessingResult.ConcurrencyConflict;
        }
    }

    private DateTime GetCurrentTime(OutboxMessage message)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        return utcNow < message.CreatedAt
            ? message.CreatedAt
            : utcNow;
    }

    private static bool IsValidRoutingKey(string value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               Encoding.UTF8.GetByteCount(value) <= MaxRoutingKeyBytes;
    }
}
