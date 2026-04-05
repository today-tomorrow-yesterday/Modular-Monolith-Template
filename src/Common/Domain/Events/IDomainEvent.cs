namespace ModularTemplate.Domain.Events;

/// <summary>
/// Marker interface for domain events.
/// </summary>
public interface IDomainEvent
{
    Guid Id { get; }

    /// <summary>
    /// The ID of the source entity that raised this event.
    /// Set by the outbox interceptor from the entity's Guid ID.
    /// </summary>
    Guid EntityId { get; init; }

    DateTime OccurredOnUtc { get; }
}
