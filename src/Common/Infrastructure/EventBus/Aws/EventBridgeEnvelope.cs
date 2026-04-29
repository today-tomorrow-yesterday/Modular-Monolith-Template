using Newtonsoft.Json;

namespace ModularTemplate.Infrastructure.EventBus.Aws;

/// <summary>
/// Represents the envelope structure of an EventBridge event delivered directly to SQS
/// (without going through the EventBridge consumer factory).
/// </summary>
/// <remarks>
/// Use this when consuming from a raw SQS queue via <see cref="SqsPollingJobBase"/>.
/// For EventBridge-connected queues routed through EventBridge consumer library, use
/// <see cref="ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer.IEventReceiverFactory"/> instead.
/// </remarks>
internal sealed record EventBridgeEnvelope(
    string Source,
    [property: JsonProperty("detail-type")] string DetailType,
    string Detail,
    DateTime Time);
