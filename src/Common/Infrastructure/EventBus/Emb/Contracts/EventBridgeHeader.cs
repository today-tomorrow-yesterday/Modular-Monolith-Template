using System.Text.Json.Serialization;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;

public class EventBridgeHeader
{
    public string? Id { get; set; }
    public string? Account { get; set; }
    public string? Time { get; set; }
    public string? Region { get; set; }

    [JsonPropertyName("detail-type")]
    public string? DetailType { get; set; }

    public string? Source { get; set; }
}
