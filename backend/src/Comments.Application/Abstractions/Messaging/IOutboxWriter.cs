using Comments.Application.IntegrationEvents;

namespace Comments.Application.Abstractions.Messaging;

public interface IOutboxWriter
{
    void Add(IIntegrationEvent integrationEvent);
}
