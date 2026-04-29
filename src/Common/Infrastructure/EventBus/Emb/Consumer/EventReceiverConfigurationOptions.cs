namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

public class EventReceiverConfigurationOptions
{
    public string AWSRegion { get; set; } = Amazon.RegionEndpoint.USEast1.SystemName;
    public int MaxMessages { get; set; } = 1;
    public int WaitTime { get; set; } = 10;

    /// <remarks>Defaults to -1 (no limit). Used for testing — do not change in application code.</remarks>
    public int MaxAttempts { get; set; } = -1;
}
