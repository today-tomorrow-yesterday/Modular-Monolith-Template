using Amazon.SQS;
using Amazon.SQS.Model;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

public interface IEventReceiver : IDisposable
{
    Task RegisterEventHandlerAsync<T>(string eventType, Func<EventBridgeMessage<T>, Task> handler, Action<EventReceiverConfigurationOptions>? configureOptions = null);
    void RegisterEventHandler<T>(string eventType, Func<EventBridgeMessage<T>, Task> handler);
    Task BeginPollingAsync(Action<EventReceiverConfigurationOptions>? configureOptions = null, CancellationToken cancellationToken = default);
}

public class EventReceiver(
    ILogger<EventReceiver> logger,
    IAmazonSQS sqsClient,
    IEventMessageDeserializer messageDeserializer,
    string account,
    string region,
    string queueName) : IEventReceiver
{
    private readonly ILogger _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IAmazonSQS _sqsClient = sqsClient ?? throw new ArgumentNullException(nameof(sqsClient));
    private readonly IEventMessageDeserializer _messageDeserializer = messageDeserializer ?? throw new ArgumentNullException(nameof(messageDeserializer));
    private readonly string _account = account ?? throw new ArgumentNullException(nameof(account));
    private readonly string _region = region ?? throw new ArgumentNullException(nameof(region));
    private readonly string _queueName = queueName ?? throw new ArgumentNullException(nameof(queueName));
    private readonly Dictionary<string, IEventHandlerRegistration> _eventRegistrations = [];
    private bool _disposedValue;

    private static readonly ActivitySource _activitySource;

    static EventReceiver()
    {
        _activitySource = new ActivitySource(nameof(EventReceiver));

        var activityListener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            SampleUsingParentId = (ref ActivityCreationOptions<string> activityOptions) => ActivitySamplingResult.AllData,
            Sample = (ref ActivityCreationOptions<ActivityContext> activityOptions) => ActivitySamplingResult.AllData
        };

        ActivitySource.AddActivityListener(activityListener);
    }

    public async Task RegisterEventHandlerAsync<T>(string eventType, Func<EventBridgeMessage<T>, Task> handler, Action<EventReceiverConfigurationOptions>? configureOptions = null)
    {
        RegisterEventHandler(eventType, handler);
        await BeginPollingAsync(configureOptions);
    }

    public void RegisterEventHandler<T>(string eventType, Func<EventBridgeMessage<T>, Task> handler)
    {
        if (string.IsNullOrWhiteSpace(eventType))
        {
            throw new ArgumentNullException(nameof(eventType), "EventType cannot be null or empty.");
        }

        if (handler is null)
        {
            throw new ArgumentNullException(nameof(handler), "Handler cannot be null.");
        }

        _logger.LogInformation("Registering event handler for EventType '{e}'", eventType);

        _eventRegistrations[eventType] = new EventHandlerRegistration<T>(eventType, _logger, _activitySource, handler);
    }

    public async Task BeginPollingAsync(Action<EventReceiverConfigurationOptions>? configureOptions = null, CancellationToken cancellationToken = default)
    {
        var counter = 0;
        var options = new EventReceiverConfigurationOptions { AWSRegion = _region };
        configureOptions?.Invoke(options);

        if (string.IsNullOrWhiteSpace(options.AWSRegion))
        {
            throw new InvalidOperationException("AWSRegion is required.");
        }

        if (_eventRegistrations.Count == 0)
        {
            _logger.LogError("No event handlers have been registered. Call RegisterEventHandler before calling BeginPollingAsync.");
            throw new InvalidOperationException("No event handlers have been registered.");
        }

        var url = $"https://sqs.{options.AWSRegion}.amazonaws.com/{_account}/{_queueName}";

        while (!_disposedValue && !cancellationToken.IsCancellationRequested && (options.MaxAttempts == -1 || counter < options.MaxAttempts))
        {
            if (options.MaxAttempts > 0)
            {
                counter++;
            }

            var response = await GetMessageAsync(_sqsClient, url, options.WaitTime, options.MaxMessages, cancellationToken);

            if (response.HttpStatusCode == System.Net.HttpStatusCode.OK
                && response.Messages is not null
                && response.Messages.Count > 0)
            {
                _logger.LogDebug("Received {count} message(s)", response.Messages.Count);
                await ProcessMessagesAsync(url, response.Messages);
            }
        }
    }

    private async Task ProcessMessagesAsync(string url, List<Message> messages)
    {
        foreach (var message in messages)
        {
            _logger.LogDebug("Received message '{id}'", message.MessageId);

            try
            {
                var header = message.Body.FromJson<EventBridgeHeader>();

                try
                {
                    if (header is not null && !string.IsNullOrEmpty(header.DetailType))
                    {
                        _logger.LogDebug("Message has DetailType: '{t}'", header.DetailType);

                        if (_eventRegistrations.TryGetValue(header.DetailType, out var registration))
                        {
                            _logger.LogDebug("Found registered handler for: '{t}'", header.DetailType);
                            await registration.HandleAsync(message.Body, _messageDeserializer);
                        }
                        else
                        {
                            _logger.LogInformation("No event registration found for: '{t}'", header.DetailType);
                        }
                    }
                    else
                    {
                        _logger.LogWarning("Message is missing DetailType and cannot be processed");
                    }

                    await DeleteMessageAsync(message, url);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Application did not process the message ({id}).", message.MessageId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to deserialize message ({id})!", message.MessageId);
            }
        }
    }

    private async Task<ReceiveMessageResponse> GetMessageAsync(IAmazonSQS sqsClient, string qUrl, int waitTime, int maxMessages, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Getting next {max} message(s)...", maxMessages);

        return await sqsClient.ReceiveMessageAsync(new ReceiveMessageRequest
        {
            QueueUrl = qUrl,
            MaxNumberOfMessages = maxMessages,
            WaitTimeSeconds = waitTime
        }, cancellationToken);
    }

    private async Task DeleteMessageAsync(Message message, string qUrl)
    {
        _logger.LogDebug("Deleting message '{id}' from queue...", message.MessageId);
        await _sqsClient.DeleteMessageAsync(qUrl, message.ReceiptHandle);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposedValue)
        {
            _disposedValue = true;
        }
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}
