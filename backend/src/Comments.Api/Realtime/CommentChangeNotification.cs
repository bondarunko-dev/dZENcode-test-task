using System.Text.Json;
using Comments.Application.IntegrationEvents;

namespace Comments.Api.Realtime;

public sealed record CommentChangeNotification(
    Guid EventId,
    string EventType,
    long CommentId,
    DateTime OccurredAt,
    long? ParentCommentId = null,
    long? AttachmentId = null)
{
    private static readonly JsonSerializerOptions SerializerOptions =
        new(JsonSerializerDefaults.Web);

    public static CommentChangeNotification? Parse(
        string routingKey,
        ReadOnlySpan<byte> body)
    {
        var isCommentCreated =
            routingKey == CommentCreatedIntegrationEvent.TypeName;

        var isAttachmentEvent = routingKey is
            AttachmentUploadedIntegrationEvent.TypeName or
            AttachmentProcessedIntegrationEvent.TypeName or
            AttachmentProcessingFailedIntegrationEvent.TypeName;

        if (!isCommentCreated && !isAttachmentEvent)
        {
            return null;
        }

        try
        {
            var notification =
                JsonSerializer.Deserialize<CommentChangeNotification>(
                    body,
                    SerializerOptions);

            if (notification is null ||
                notification.EventId == Guid.Empty ||
                notification.EventType != routingKey ||
                notification.CommentId <= 0 ||
                notification.OccurredAt == default)
            {
                return null;
            }

            if (isCommentCreated &&
                notification.ParentCommentId is <= 0)
            {
                return null;
            }

            if (isAttachmentEvent &&
                notification.AttachmentId is not > 0)
            {
                return null;
            }

            return notification;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
