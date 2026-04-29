namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;

public class EventBridgeMessage<T> : EventBridgeHeader
{
    public EventMessage<T>? Detail { get; set; }
}
