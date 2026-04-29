using System.ComponentModel.DataAnnotations;

namespace ModularTemplate.Infrastructure.EventBus.Aws;

/// <summary>
/// Configuration options for direct SQS queue consumption via <see cref="SqsPollingJobBase"/>.
/// </summary>
/// <remarks>
/// Use this for queues that are NOT connected to an EventBridge event bus.
/// For EventBridge-routed queues, use <see cref="Emb.EmbConsumerOptions"/> instead.
/// </remarks>
public sealed class SqsConsumerOptions : IValidatableObject
{
    public const string SectionName = "Messaging:SqsConsumer";

    public string SqsQueueUrl { get; set; } = string.Empty;
    public int PollingIntervalSeconds { get; init; }
    public int MaxMessages { get; init; }
    public int VisibilityTimeoutSeconds { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(SqsQueueUrl))
        {
            if (PollingIntervalSeconds <= 0)
            {
                yield return new ValidationResult(
                    "PollingIntervalSeconds must be positive when SQS is configured.",
                    [nameof(PollingIntervalSeconds)]);
            }

            if (MaxMessages <= 0 || MaxMessages > 10)
            {
                yield return new ValidationResult(
                    "MaxMessages must be between 1 and 10.",
                    [nameof(MaxMessages)]);
            }

            if (VisibilityTimeoutSeconds <= 0)
            {
                yield return new ValidationResult(
                    "VisibilityTimeoutSeconds must be positive.",
                    [nameof(VisibilityTimeoutSeconds)]);
            }
        }
    }
}
