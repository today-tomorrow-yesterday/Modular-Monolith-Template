namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

public class EventReceiverFactoryConfigurationOptions
{
    public string? AWSAccountId { get; set; }
    public string? AWSRegion { get; set; }

    public EventReceiverFactoryConfigurationOptions()
    {
        AWSAccountId = Environment.GetEnvironmentVariable("AWS_ACCOUNT_ID");

        AWSRegion = Environment.GetEnvironmentVariable("AWS_REGION")
            ?? Environment.GetEnvironmentVariable("AWS_DEFAULT_REGION");
    }
}
