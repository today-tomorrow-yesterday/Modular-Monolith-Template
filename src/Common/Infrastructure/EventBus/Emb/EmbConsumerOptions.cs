using System.ComponentModel.DataAnnotations;

namespace ModularTemplate.Infrastructure.EventBus.Emb;

public sealed class EmbConsumerOptions
{
    public const string SectionName = "Messaging:EmbConsumer";

    [Required]
    public string QueueName { get; init; } = string.Empty;

    public int MaxMessages { get; init; } = 1;

    public int WaitTimeSeconds { get; init; } = 10;
}
