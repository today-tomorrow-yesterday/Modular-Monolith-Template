using ModularTemplate.Domain.Events;

namespace Modules.SampleOrders.Domain.Orders.Events;

public sealed record OrderLineRemovedDomainEvent(Guid LineId) : DomainEvent;
