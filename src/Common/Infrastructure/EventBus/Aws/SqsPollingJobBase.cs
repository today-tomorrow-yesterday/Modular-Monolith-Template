using Amazon.SQS;
using Amazon.SQS.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Quartz;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Application.FeatureManagement;
using ModularTemplate.Infrastructure.FeatureManagement;

namespace ModularTemplate.Infrastructure.EventBus.Aws;

/// <summary>
/// Base class for Quartz jobs that poll a raw SQS queue (not connected to EventBridge).
/// </summary>
/// <remarks>
/// Use this for queues that receive messages directly — for example from an internal
/// service-to-service flow that does not route through the EventBridge consumer library event bus.
///
/// For EventBridge-connected queues, use <see cref="Emb.EmbConsumerWorkerBase"/> instead,
/// which handles the EventBridge envelope, large-payload S3 fallback, and distributed tracing.
/// </remarks>
[DisallowConcurrentExecution]
public abstract class SqsPollingJobBase(
    IAmazonSQS sqsClient,
    IEventDispatcher eventDispatcher,
    IOptions<SqsConsumerOptions> options,
    IFeatureFlagService featureFlagService,
    ILogger logger) : IJob
{
    private readonly IAmazonSQS _sqsClient = sqsClient;
    private readonly IEventDispatcher _eventDispatcher = eventDispatcher;
    private readonly SqsConsumerOptions _options = options.Value;
    private readonly IFeatureFlagService _featureFlagService = featureFlagService;
    private readonly ILogger _logger = logger;

    protected abstract string ModuleName { get; }

    public async Task Execute(IJobExecutionContext context)
    {
        if (!_featureFlagService.IsEnabled(InfrastructureFeatures.BackgroundJobs))
        {
            _logger.LogDebug(
                "{Module} - SQS polling is disabled via feature flag. Messages will remain in queue.",
                ModuleName);
            return;
        }

        _logger.LogDebug("{Module} - Polling SQS queue for messages", ModuleName);

        var request = new ReceiveMessageRequest
        {
            QueueUrl = _options.SqsQueueUrl,
            MaxNumberOfMessages = _options.MaxMessages,
            WaitTimeSeconds = 20,
            VisibilityTimeout = _options.VisibilityTimeoutSeconds
        };

        var response = await _sqsClient.ReceiveMessageAsync(request, context.CancellationToken);

        if (response.Messages.Count == 0)
        {
            _logger.LogDebug("{Module} - No messages received from SQS queue", ModuleName);
            return;
        }

        _logger.LogInformation("{Module} - Received {Count} messages from SQS queue", ModuleName, response.Messages.Count);

        foreach (var message in response.Messages)
        {
            await ProcessMessageAsync(message, context.CancellationToken);
        }

        _logger.LogInformation("{Module} - Completed processing SQS messages", ModuleName);
    }

    private async Task ProcessMessageAsync(Message message, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogDebug("{Module} - Processing message {MessageId}", ModuleName, message.MessageId);

            var envelope = JsonConvert.DeserializeObject<EventBridgeEnvelope>(message.Body);

            if (envelope is null)
            {
                _logger.LogWarning(
                    "{Module} - Failed to deserialize message {MessageId} as EventBridge envelope",
                    ModuleName, message.MessageId);
                return;
            }

            await _eventDispatcher.DispatchAsync(envelope.DetailType, envelope.Detail, cancellationToken);

            await _sqsClient.DeleteMessageAsync(_options.SqsQueueUrl, message.ReceiptHandle, cancellationToken);

            _logger.LogDebug("{Module} - Successfully processed and deleted message {MessageId}", ModuleName, message.MessageId);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "{Module} - Error processing message {MessageId}. Message will be retried after visibility timeout.",
                ModuleName, message.MessageId);
        }
    }
}
