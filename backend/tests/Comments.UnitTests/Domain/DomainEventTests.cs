using Comments.Domain.Common;
using Xunit;

namespace Comments.UnitTests.Domain;

public sealed class DomainEventTests
{
    private sealed class TestEntity : Entity
    {
        public void RegisterEvent(IDomainEvent domainEvent)
        {
            RaiseDomainEvent(domainEvent);
        }
    }

    private sealed record TestDomainEvent(
        Guid EventId,
        DateTime OccurredAt
    ) : IDomainEvent;

    private static TestDomainEvent CreateEvent()
    {
        return new TestDomainEvent(
            Guid.NewGuid(),
            DateTime.UtcNow);
    }

    [Fact]
    public void DomainEvents_NewEntity_IsEmpty()
    {
        // Arrange
        var entity = new TestEntity();

        // Assert
        Assert.Empty(entity.DomainEvents);
    }

    [Fact]
    public void RaiseDomainEvent_ValidEvent_AddsEvent()
    {
        // Arrange
        var entity = new TestEntity();
        var domainEvent = CreateEvent();

        // Act
        entity.RegisterEvent(domainEvent);

        // Assert
        Assert.Same(
            domainEvent,
            Assert.Single(entity.DomainEvents));
    }

    [Fact]
    public void RaiseDomainEvent_MultipleEvents_PreservesOrder()
    {
        // Arrange
        var entity = new TestEntity();

        var firstEvent = CreateEvent();
        var secondEvent = CreateEvent();
        var thirdEvent = CreateEvent();

        // Act
        entity.RegisterEvent(firstEvent);
        entity.RegisterEvent(secondEvent);
        entity.RegisterEvent(thirdEvent);

        // Assert
        Assert.Collection(
            entity.DomainEvents,
            item => Assert.Same(firstEvent, item),
            item => Assert.Same(secondEvent, item),
            item => Assert.Same(thirdEvent, item));
    }

    [Fact]
    public void RaiseDomainEvent_NullEvent_ThrowsArgumentNullException()
    {
        // Arrange
        var entity = new TestEntity();

        // Act and Assert
        Assert.Throws<ArgumentNullException>(
            () => entity.RegisterEvent(null!));

        Assert.Empty(entity.DomainEvents);
    }

    [Fact]
    public void ClearDomainEvents_WithRegisteredEvents_RemovesAllEvents()
    {
        // Arrange
        var entity = new TestEntity();

        entity.RegisterEvent(CreateEvent());
        entity.RegisterEvent(CreateEvent());

        // Act
        entity.ClearDomainEvents();

        // Assert
        Assert.Empty(entity.DomainEvents);
    }

    [Fact]
    public void ClearDomainEvents_EmptyCollection_RemainsEmpty()
    {
        // Arrange
        var entity = new TestEntity();

        // Act
        entity.ClearDomainEvents();
        entity.ClearDomainEvents();

        // Assert
        Assert.Empty(entity.DomainEvents);
    }

    [Fact]
    public void RaiseDomainEvent_AfterClear_AddsNewEvent()
    {
        // Arrange
        var entity = new TestEntity();

        entity.RegisterEvent(CreateEvent());
        entity.ClearDomainEvents();

        var newEvent = CreateEvent();

        // Act
        entity.RegisterEvent(newEvent);

        // Assert
        Assert.Same(
            newEvent,
            Assert.Single(entity.DomainEvents));
    }

    [Fact]
    public void DomainEvents_ExternalModification_IsNotAllowed()
    {
        // Arrange
        var entity = new TestEntity();
        var domainEvent = CreateEvent();

        entity.RegisterEvent(domainEvent);

        var collection =
            Assert.IsAssignableFrom<ICollection<IDomainEvent>>(
                entity.DomainEvents);

        // Act and Assert
        Assert.True(collection.IsReadOnly);

        Assert.Throws<NotSupportedException>(
            () => collection.Add(CreateEvent()));

        Assert.Same(
            domainEvent,
            Assert.Single(entity.DomainEvents));
    }
}
