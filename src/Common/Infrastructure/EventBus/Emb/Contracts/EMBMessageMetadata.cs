namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;

public class EventMessageMetadata
{
    public bool ForwardToEmb { get; set; } = false;
    public TraceContext TraceContext { get; set; }
    public string? MessageId { get; set; }
    public string? Reporter { get; set; }
    public string? EventType { get; set; }
    public string? EventVersion { get; set; } = "1.0";
    public string[] LimitToParties { get; set; } = [];
    public string? Environment { get; set; }

    public EventMessageMetadata()
    {
        TraceContext = new TraceContext();
    }
}
