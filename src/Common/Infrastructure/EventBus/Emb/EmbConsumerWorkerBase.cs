using System.Text.Json;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModularTemplate.Application.EventBus;
using ModularTemplate.Application.FeatureManagement;
using ModularTemplate.Infrastructure.FeatureManagement;

namespace ModularTemplate.Infrastructure.EventBus.Emb;

/// <summary>
/// Base class for BackgroundService workers that consume events from an EventBridge consumer library SQS queue.
/// </summary>
/// <remarks>
/// Subclasses implement <see cref="RegisterHandlers"/> to declare which event types they
/// subscribe to. Each handler should call <see cref="Dispatch"/> to route the event through
/// <see cref="IEventDispatcher"/> to the module's registered <see cref="IIntegrationEventHandler{TEvent}"/> implementations.
///
/// In non-development environments, <see cref="IEventReceiverFactory"/> should be backed by
/// the real ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer package rather than the stub in Emb/Stubs/EMBConsumer.cs.
/// </remarks>
public abstract class EmbConsumerWorkerBase(
    IEventReceiverFactory receiverFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<EmbConsumerOptions> options,
    ILogger logger) : BackgroundService
{
    private readonly EmbConsumerOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using (var scope = scopeFactory.CreateScope())
        {
            var featureFlag = scope.ServiceProvider.GetRequiredService<IFeatureFlagService>();
            if (!featureFlag.IsEnabled(InfrastructureFeatures.BackgroundJobs))
            {
                logger.LogInformation("EMB consumer is disabled via BackgroundJobs feature flag.");
                return;
            }
        }

        using var receiver = receiverFactory.GetEventReceiver(_options.QueueName);

        RegisterHandlers(receiver);

        logger.LogInformation("Starting EMB consumer for queue '{QueueName}'", _options.QueueName);

        await receiver.BeginPollingAsync(cfg =>
        {
            cfg.MaxMessages = _options.MaxMessages;
            cfg.WaitTime = _options.WaitTimeSeconds;
        }, stoppingToken);
    }

    /// <summary>
    /// Registers event type handlers on the receiver. Called once before polling begins.
    /// </summary>
    /// <example>
    /// <code>
    /// protected override void RegisterHandlers(IEventReceiver receiver)
    /// {
    ///     receiver.RegisterEventHandler&lt;JsonElement&gt;("mt.sales.productCreated", Dispatch);
    ///     receiver.RegisterEventHandler&lt;JsonElement&gt;("mt.sales.productUpdated", Dispatch);
    /// }
    /// </code>
    /// </example>
    protected abstract void RegisterHandlers(IEventReceiver receiver);

    /// <summary>
    /// Extracts the event payload from the EMB envelope and dispatches it to
    /// the module's registered integration event handlers via <see cref="IEventDispatcher"/>.
    /// </summary>
    protected async Task Dispatch(EventBridgeMessage<JsonElement> msg)
    {
        var detailType = msg.DetailType ?? string.Empty;
        var dataJson = JsonSerializer.Serialize(msg.Detail?.Data);

        using var scope = scopeFactory.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IEventDispatcher>();
        await dispatcher.DispatchAsync(detailType, dataJson, CancellationToken.None);
    }
}
