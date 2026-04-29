namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;

public class EventMessage<T>
{
    public EventMessageMetadata Metadata { get; set; } = new();
    public T? Data { get; set; }
}
