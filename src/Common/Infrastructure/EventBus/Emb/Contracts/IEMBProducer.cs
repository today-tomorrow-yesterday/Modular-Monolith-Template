namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;

public interface IEventBridgeProducer
{
    Task SendEventAsync<T>(string source, string detailType, EventMessage<T> message);
}
