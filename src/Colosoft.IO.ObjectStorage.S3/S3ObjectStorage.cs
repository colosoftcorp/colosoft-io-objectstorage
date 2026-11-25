using Amazon.S3;
using Amazon.S3.Model;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage.S3;

internal sealed class S3ObjectStorage : IGlobalObjectStorage
{
    private readonly IAmazonS3 client;
    private readonly ObjectStorageOptions options;
    private readonly Func<string> bucket;
    private readonly S3BucketRegistry buckets;

    public S3ObjectStorage(IAmazonS3 client, ObjectStorageOptions options, IObjectStorageTenant tenant, S3BucketRegistry buckets)
        : this(client, options, ObjectStorageEnvironment.TenantBucketProvider(options, tenant), buckets)
    {
    }

    internal S3ObjectStorage(IAmazonS3 client, ObjectStorageOptions options, Func<string> bucket, S3BucketRegistry buckets)
    {
        this.client = client;
        this.options = options;
        this.bucket = bucket;
        this.buckets = buckets;
    }

    public async Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        if (content == null)
        {
            throw new ArgumentNullException(nameof(content));
        }

        var name = this.bucket();

        await this.buckets.Ensure(this.client, name, this.options.Environment!, cancellationToken).ConfigureAwait(false);

        await this.client.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = name,
                Key = key,
                InputStream = content,
                ContentType = contentType,
                AutoCloseStream = false,
                UseChunkEncoding = false,
            },
            cancellationToken).ConfigureAwait(false);
    }

    public Task<byte[]?> Get(string key, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        return S3Objects.Read(this.client, this.bucket(), key, cancellationToken);
    }

    public Task<bool> CopyTo(string key, Stream destination, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        if (destination == null)
        {
            throw new ArgumentNullException(nameof(destination));
        }

        return S3Objects.CopyTo(this.client, this.bucket(), key, destination, cancellationToken);
    }

    public async Task Delete(string key, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        try
        {
            await this.client.DeleteObjectAsync(this.bucket(), key, cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
        }
    }

    public async IAsyncEnumerable<ObjectStorageEntry> List(string prefix, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var request = new ListObjectsV2Request
        {
            BucketName = this.bucket(),
            Prefix = prefix,
        };

        while (true)
        {
            ListObjectsV2Response response;

            try
            {
                response = await this.client.ListObjectsV2Async(request, cancellationToken).ConfigureAwait(false);
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                yield break;
            }

            foreach (var item in response.S3Objects ?? new List<S3Object>())
            {
                if (item.Key == ObjectStorageBuckets.EnvironmentMarkerKey)
                {
                    continue;
                }

                yield return new ObjectStorageEntry(
                    item.Key,
                    item.Size ?? 0,
                    item.LastModified.HasValue ? new DateTimeOffset(item.LastModified.Value.ToUniversalTime()) : DateTimeOffset.MinValue);
            }

            if (response.IsTruncated != true || string.IsNullOrEmpty(response.NextContinuationToken))
            {
                yield break;
            }

            request.ContinuationToken = response.NextContinuationToken;
        }
    }

    public async Task<bool> BelongsToEnvironment(CancellationToken cancellationToken) =>
        ObjectStorageEnvironment.Matches(
            await S3Objects.Read(this.client, this.bucket(), ObjectStorageBuckets.EnvironmentMarkerKey, cancellationToken).ConfigureAwait(false),
            this.options.Environment!);
}
