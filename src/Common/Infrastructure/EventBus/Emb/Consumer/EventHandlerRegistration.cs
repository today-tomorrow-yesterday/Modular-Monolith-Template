using ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

internal interface IEventHandlerRegistration
{
    Task HandleAsync(string messageBody, IEventMessageDeserializer deserializer);
}

internal class EventHandlerRegistration<T>(
    string eventType,
    ILogger logger,
    ActivitySource activitySource,
    Func<EventBridgeMessage<T>, Task> handler) : IEventHandlerRegistration
{
    private readonly string _eventType = eventType ?? throw new ArgumentNullException(nameof(eventType));
    private readonly ILogger _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly ActivitySource _activitySource = activitySource ?? throw new ArgumentNullException(nameof(activitySource));
    private readonly Func<EventBridgeMessage<T>, Task> _handler = handler ?? throw new ArgumentNullException(nameof(handler));

    public async Task HandleAsync(string messageBody, IEventMessageDeserializer deserializer)
    {
        Activity? activity = null;

        try
        {
            var msg = await deserializer.DeserializeMessageAsync<T>(messageBody);

            if (IsValidEventBridgeMessage(msg))
            {
                if (!msg.Detail!.Metadata!.TraceContext.IsEmpty())
                {
                    _logger.LogDebug("Starting activity for TraceId '{id}'", msg.Detail.Metadata.TraceContext.TraceId);
                    activity = _activitySource.StartActivity(
                        $"{msg.Detail.Metadata.EventType}",
                        ActivityKind.Consumer,
                        msg.Detail.Metadata.TraceContext.TraceId);
                }
                else
                {
                    _logger.LogDebug("Starting new activity");
                    activity = _activitySource.StartActivity($"{msg.Detail.Metadata.EventType}", ActivityKind.Consumer);
                }

                if (string.Equals(msg.Detail.Metadata.EventType, _eventType, StringComparison.InvariantCultureIgnoreCase))
                {
                    _logger.LogDebug("Passing message '{id}' ({type}) to handler", msg.Detail.Metadata.MessageId, msg.Detail.Metadata.EventType);
                    await _handler(msg);
                }
                else
                {
                    _logger.LogDebug(
                        "Message '{id}' ({type}) does not match event type '{e}' and will not be passed to the application",
                        msg.Detail!.Metadata!.MessageId, msg.Detail.Metadata.EventType, _eventType);
                }
            }
        }
        finally
        {
            activity?.Stop();
        }
    }

    private static bool IsValidEventBridgeMessage(EventBridgeMessage<T>? message)
        => message != null
           && message.Detail != null
           && message.Detail.Metadata != null
           && !string.IsNullOrEmpty(message.Detail.Metadata.EventType);
}
