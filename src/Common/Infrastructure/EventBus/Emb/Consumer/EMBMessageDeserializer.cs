using Amazon.S3;
using Amazon.S3.Model;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;
using ModularTemplate.Infrastructure.EventBus.EventBridge.Core;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Consumer;

public interface IEventMessageDeserializer
{
    Task<EventBridgeMessage<T>> DeserializeMessageAsync<T>(string message);
}

public class EventMessageDeserializer(
    ILogger<EventMessageDeserializer> logger,
    IAmazonS3ClientFactory amazonS3ClientFactory,
    string region) : IEventMessageDeserializer
{
    private readonly ILogger<EventMessageDeserializer> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IAmazonS3ClientFactory _amazonS3ClientFactory = amazonS3ClientFactory ?? throw new ArgumentNullException(nameof(amazonS3ClientFactory));
    private readonly string _region = region ?? throw new ArgumentNullException(nameof(region));

    public async Task<EventBridgeMessage<T>> DeserializeMessageAsync<T>(string message)
    {
        EventBridgeMessage<LargePayloadMessage>? largePayload = null;

        if (message.Contains("LPBucket", StringComparison.OrdinalIgnoreCase)
            && message.Contains("LPKey", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                largePayload = message.FromJson<EventBridgeMessage<LargePayloadMessage>>();
            }
            catch (JsonException)
            {
                _logger.LogDebug("Message was not deserialized to large payload.");
            }
        }

        if (largePayload is not null
            && largePayload.Detail is not null
            && largePayload.Detail.Data is not null
            && largePayload.Detail.Data.IsValid())
        {
            _logger.LogTrace(
                "Message is a LargePayload '{key}' and will be fetched from S3 bucket '{bucket}'",
                largePayload.Detail.Data.LPKey,
                largePayload.Detail.Data.LPBucket);

            var s3Client = _amazonS3ClientFactory.Create(_region);
            var request = new GetObjectRequest
            {
                BucketName = largePayload.Detail.Data.LPBucket,
                Key = largePayload.Detail.Data.LPKey,
                RequestPayer = RequestPayer.Requester
            };

            var largePayloadResponse = await s3Client.GetObjectAsync(request);

            if (largePayloadResponse is null || largePayloadResponse.HttpStatusCode != System.Net.HttpStatusCode.OK)
            {
                _logger.LogError("Large payload data not found in bucket {bucket}.", largePayload.Detail.Data.LPBucket);
                throw new LargePayloadHandlingException($"Large payload data not found in bucket {largePayload.Detail.Data.LPBucket}.");
            }

            using var reader = new StreamReader(largePayloadResponse.ResponseStream);
            var json = reader.ReadToEnd();

            if (string.IsNullOrWhiteSpace(json))
            {
                _logger.LogError("Large payload data for message is empty.");
                throw new LargePayloadHandlingException($"Large payload data for message {largePayload.Id} is empty.");
            }

            var msg = json.FromJson<EventMessage<T>>();

            return new EventBridgeMessage<T>
            {
                Id = largePayload.Id,
                Source = largePayload.Source,
                Time = largePayload.Time,
                DetailType = largePayload.DetailType,
                Account = largePayload.Account,
                Region = largePayload.Region,
                Detail = msg
            };
        }
        else
        {
            _logger.LogDebug("Message is not a LargePayload, deserializing directly from message body");
            return message.FromJson<EventBridgeMessage<T>>();
        }
    }
}
