using Amazon.SQS;
using Microsoft.Extensions.Logging;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

public interface IEventReceiverFactory
{
    IEventReceiver GetEventReceiver(string queueName);
}

public class EventReceiverFactory(
    ILogger<EventReceiverFactory> logger,
    ILoggerFactory loggerFactory,
    IAmazonSQS sqsClient,
    IEventMessageDeserializer messageDeserializer,
    string account,
    string region) : IEventReceiverFactory
{
    private readonly ILogger _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly ILoggerFactory _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
    private readonly IAmazonSQS _sqsClient = sqsClient ?? throw new ArgumentNullException(nameof(sqsClient));
    private readonly IEventMessageDeserializer _messageDeserializer = messageDeserializer ?? throw new ArgumentNullException(nameof(messageDeserializer));
    private readonly string _account = account ?? throw new ArgumentNullException(nameof(account));
    private readonly string _region = region ?? throw new ArgumentNullException(nameof(region));

    public IEventReceiver GetEventReceiver(string queueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(queueName);

        _logger.LogInformation("Creating EventReceiver for queue '{queue}'", queueName);

        return new EventReceiver(
            _loggerFactory.CreateLogger<EventReceiver>(),
            _sqsClient,
            _messageDeserializer,
            _account,
            _region,
            queueName);
    }
}
