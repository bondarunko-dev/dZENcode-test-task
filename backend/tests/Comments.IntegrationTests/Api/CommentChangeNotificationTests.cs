using System.Text.Json;
using Comments.Api.Realtime;
using Comments.Application.IntegrationEvents;

namespace Comments.IntegrationTests.Api;

public sealed class CommentChangeNotificationTests
{
    private static readonly JsonSerializerOptions SerializerOptions =
        new(JsonSerializerDefaults.Web);

    private static readonly DateTime OccurredAt =
        new(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(null)]
    [InlineData(15L)]
    public void Parse_CommentCreated_ShouldPreserveParentId(
        long? parentId)
    {
        var integrationEvent =
            new CommentCreatedIntegrationEvent(
                Guid.NewGuid(),
                OccurredAt,
                25,
                parentId);

        var result = Assert.IsType<CommentChangeNotification>(
            Parse(integrationEvent));

        Assert.Equal(integrationEvent.EventId, result.EventId);
        Assert.Equal(integrationEvent.EventType, result.EventType);
        Assert.Equal(25, result.CommentId);
        Assert.Equal(parentId, result.ParentCommentId);
        Assert.Equal(OccurredAt, result.OccurredAt);
        Assert.Null(result.AttachmentId);
    }

    [Theory]
    [InlineData(AttachmentUploadedIntegrationEvent.TypeName)]
    [InlineData(AttachmentProcessedIntegrationEvent.TypeName)]
    [InlineData(AttachmentProcessingFailedIntegrationEvent.TypeName)]
    public void Parse_AttachmentEvent_ShouldPreserveAttachmentId(
        string eventType)
    {
        var eventId = Guid.NewGuid();

        IIntegrationEvent integrationEvent = eventType switch
        {
            AttachmentUploadedIntegrationEvent.TypeName =>
                new AttachmentUploadedIntegrationEvent(
                    eventId, OccurredAt, 10, 25),

            AttachmentProcessedIntegrationEvent.TypeName =>
                new AttachmentProcessedIntegrationEvent(
                    eventId, OccurredAt, 10, 25),

            AttachmentProcessingFailedIntegrationEvent.TypeName =>
                new AttachmentProcessingFailedIntegrationEvent(
                    eventId, OccurredAt, 10, 25),

            _ => throw new InvalidOperationException()
        };

        var result = Assert.IsType<CommentChangeNotification>(
            Parse(integrationEvent));

        Assert.Equal(eventId, result.EventId);
        Assert.Equal(eventType, result.EventType);
        Assert.Equal(25, result.CommentId);
        Assert.Equal(10, result.AttachmentId);
        Assert.Null(result.ParentCommentId);
        Assert.Equal(OccurredAt, result.OccurredAt);
    }

    [Fact]
    public void Parse_InvalidJson_ShouldReturnNull()
    {
        var result = CommentChangeNotification.Parse(
            CommentCreatedIntegrationEvent.TypeName,
            "invalid-json"u8);

        Assert.Null(result);
    }

    [Fact]
    public void Parse_UnsupportedEvent_ShouldReturnNull()
    {
        var result = CommentChangeNotification.Parse(
            "Unsupported.v1",
            "{}"u8);

        Assert.Null(result);
    }

    [Fact]
    public void Parse_MismatchedRoutingKey_ShouldReturnNull()
    {
        var integrationEvent =
            new CommentCreatedIntegrationEvent(
                Guid.NewGuid(),
                OccurredAt,
                25,
                null);

        var result = CommentChangeNotification.Parse(
            AttachmentProcessedIntegrationEvent.TypeName,
            Serialize(integrationEvent));

        Assert.Null(result);
    }

    [Fact]
    public void Parse_EmptyEventId_ShouldReturnNull()
    {
        var integrationEvent =
            new CommentCreatedIntegrationEvent(
                Guid.Empty,
                OccurredAt,
                25,
                null);

        Assert.Null(Parse(integrationEvent));
    }

    [Fact]
    public void Parse_InvalidCommentId_ShouldReturnNull()
    {
        var integrationEvent =
            new CommentCreatedIntegrationEvent(
                Guid.NewGuid(),
                OccurredAt,
                0,
                null);

        Assert.Null(Parse(integrationEvent));
    }

    [Fact]
    public void Parse_InvalidParentCommentId_ShouldReturnNull()
    {
        var integrationEvent =
            new CommentCreatedIntegrationEvent(
                Guid.NewGuid(),
                OccurredAt,
                25,
                -1);

        Assert.Null(Parse(integrationEvent));
    }

    [Fact]
    public void Parse_InvalidAttachmentId_ShouldReturnNull()
    {
        var integrationEvent =
            new AttachmentProcessedIntegrationEvent(
                Guid.NewGuid(),
                OccurredAt,
                0,
                25);

        Assert.Null(Parse(integrationEvent));
    }

    private static CommentChangeNotification? Parse(
        IIntegrationEvent integrationEvent)
    {
        return CommentChangeNotification.Parse(
            integrationEvent.EventType,
            Serialize(integrationEvent));
    }

    private static byte[] Serialize(
        IIntegrationEvent integrationEvent)
    {
        return JsonSerializer.SerializeToUtf8Bytes(
            integrationEvent,
            integrationEvent.GetType(),
            SerializerOptions);
    }
}
