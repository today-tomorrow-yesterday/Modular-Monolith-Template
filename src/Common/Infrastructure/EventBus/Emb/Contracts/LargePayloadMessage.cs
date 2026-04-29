namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;

public class LargePayloadMessage
{
    public string? LPBucket { get; set; }
    public string? LPKey { get; set; }
    public bool IsValid() => !string.IsNullOrEmpty(LPBucket) && !string.IsNullOrEmpty(LPKey);
}
