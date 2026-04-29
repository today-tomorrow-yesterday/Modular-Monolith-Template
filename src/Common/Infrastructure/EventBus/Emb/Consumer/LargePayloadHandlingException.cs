namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

public class LargePayloadHandlingException(string message) : InvalidOperationException(message)
{
}
