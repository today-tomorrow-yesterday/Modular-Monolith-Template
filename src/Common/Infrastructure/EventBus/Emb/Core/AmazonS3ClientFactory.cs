using Amazon.S3;
using System.Collections.Concurrent;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Core;

public interface IAmazonS3ClientFactory
{
    IAmazonS3 Create(string region);
}

public class AmazonS3ClientFactory : IAmazonS3ClientFactory
{
    private readonly string? _accessKey;
    private readonly string? _secretAccessKey;
    private readonly ConcurrentDictionary<string, IAmazonS3> _clients = new(StringComparer.OrdinalIgnoreCase);

    public AmazonS3ClientFactory() { }

    public AmazonS3ClientFactory(string accessKey, string secretAccessKey)
    {
        _accessKey = accessKey ?? throw new ArgumentNullException(nameof(accessKey));
        _secretAccessKey = secretAccessKey ?? throw new ArgumentNullException(nameof(secretAccessKey));
    }

    public IAmazonS3 Create(string region)
    {
        if (region is null)
        {
            throw new ArgumentNullException(nameof(region), "Region cannot be null or empty.");
        }

        return _clients.GetOrAdd(region, r =>
        {
            var regionEndpoint = Amazon.RegionEndpoint.GetBySystemName(r);

            if (_accessKey is not null && _secretAccessKey is not null)
            {
                return new AmazonS3Client(_accessKey, _secretAccessKey, regionEndpoint);
            }

            return new AmazonS3Client(regionEndpoint);
        });
    }
}
