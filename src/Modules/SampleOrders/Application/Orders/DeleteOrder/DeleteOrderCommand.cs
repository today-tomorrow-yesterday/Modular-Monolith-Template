using ModularTemplate.Application.Messaging;

namespace Modules.SampleOrders.Application.Orders.DeleteOrder;

public sealed record DeleteOrderCommand(Guid OrderId) : ICommand;
