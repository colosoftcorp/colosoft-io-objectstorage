using Amazon.S3;
using Amazon.S3.Model;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage.S3;

internal sealed class S3BucketRegistry
{
    private readonly ConcurrentDictionary<string, Lazy<SemaphoreSlim>> locks = new ConcurrentDictionary<string, Lazy<SemaphoreSlim>>(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> ready = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);

    public async Task Ensure(IAmazonS3 client, string bucket, string environment, CancellationToken cancellationToken)
    {
        if (this.ready.ContainsKey(bucket))
        {
            return;
        }

        var semaphore = this.locks.GetOrAdd(bucket, _ => new Lazy<SemaphoreSlim>(() => new SemaphoreSlim(1, 1))).Value;

        await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (this.ready.ContainsKey(bucket))
            {
                return;
            }

            await Create(client, bucket, cancellationToken).ConfigureAwait(false);
            await Mark(client, bucket, environment, cancellationToken).ConfigureAwait(false);

            this.ready[bucket] = true;
        }
        finally
        {
            semaphore.Release();
        }
    }

    private static async Task Create(IAmazonS3 client, string bucket, CancellationToken cancellationToken)
    {
        try
        {
            await client.PutBucketAsync(new PutBucketRequest { BucketName = bucket, UseClientRegion = true }, cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode == "BucketAlreadyOwnedByYou" || ex.ErrorCode == "BucketAlreadyExists")
        {
        }
    }

    private static async Task Mark(IAmazonS3 client, string bucket, string environment, CancellationToken cancellationToken)
    {
        var marker = await S3Objects.Read(client, bucket, ObjectStorageBuckets.EnvironmentMarkerKey, cancellationToken).ConfigureAwait(false);

        if (marker == null)
        {
            using (var content = new MemoryStream(ObjectStorageEnvironment.CreateMarker(environment), false))
            {
                await client.PutObjectAsync(
                    new PutObjectRequest
                    {
                        BucketName = bucket,
                        Key = ObjectStorageBuckets.EnvironmentMarkerKey,
                        InputStream = content,
                        ContentType = "text/plain",
                        AutoCloseStream = false,
                        UseChunkEncoding = false,
                    },
                    cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        if (!ObjectStorageEnvironment.Matches(marker, environment))
        {
            throw ObjectStorageEnvironment.Mismatch(bucket, marker, environment);
        }
    }
}
