using Amazon.S3;
using Amazon.S3.Model;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage.S3;

internal sealed class S3ObjectStorage : IGlobalObjectStorage
{
    private const long Megabyte = 1024 * 1024;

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

        if (content.CanSeek && content.Length - content.Position <= this.options.MultipartThresholdMegabytes * Megabyte)
        {
            await this.PutSingle(name, key, content, contentType, cancellationToken).ConfigureAwait(false);

            return;
        }

        await this.PutMultipart(name, key, content, contentType, cancellationToken).ConfigureAwait(false);
    }

    public Task<ObjectStorageContent?> OpenRead(string key, CancellationToken cancellationToken) =>
        this.OpenRead(key, 0, null, cancellationToken);

    public async Task<ObjectStorageContent?> OpenRead(string key, long offset, long? length, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);
        ObjectStorageRange.Validate(offset, length);

        var name = this.bucket();

        if (offset == 0 && !length.HasValue)
        {
            return await this.Open(name, key, null, cancellationToken).ConfigureAwait(false);
        }

        var entry = await this.Stat(key, cancellationToken).ConfigureAwait(false);

        if (entry == null)
        {
            return null;
        }

        var range = ObjectStorageRange.Resolve(offset, length, entry.Length);

        if (range.Length == 0)
        {
            return new ObjectStorageContent(new MemoryStream(Array.Empty<byte>(), false), 0, entry.Length, entry.ContentType, entry.LastModified, null);
        }

        return await this.Open(name, key, new ByteRange(range.Offset, range.Offset + range.Length - 1), cancellationToken).ConfigureAwait(false);
    }

    public async Task<ObjectStorageEntry?> Stat(string key, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        try
        {
            var response = await this.client.GetObjectMetadataAsync(this.bucket(), key, cancellationToken).ConfigureAwait(false);

            return new ObjectStorageEntry(key, response.Headers.ContentLength, ToDateTimeOffset(response.LastModified), response.Headers.ContentType);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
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

                yield return new ObjectStorageEntry(item.Key, item.Size ?? 0, ToDateTimeOffset(item.LastModified));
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

    private static DateTimeOffset ToDateTimeOffset(DateTime? value) =>
        value.HasValue ? new DateTimeOffset(value.Value.ToUniversalTime()) : DateTimeOffset.MinValue;

    private static long TotalLength(string? contentRange, long length)
    {
        var separator = contentRange?.LastIndexOf('/') ?? -1;

        return separator >= 0 && long.TryParse(contentRange!.Substring(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var total)
            ? total
            : length;
    }

    private static async Task<int> Fill(Stream content, byte[] buffer, CancellationToken cancellationToken)
    {
        var filled = 0;

        while (filled < buffer.Length)
        {
            var read = await content.ReadAsync(buffer, filled, buffer.Length - filled, cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                break;
            }

            filled += read;
        }

        return filled;
    }

    private async Task<ObjectStorageContent?> Open(string name, string key, ByteRange? range, CancellationToken cancellationToken)
    {
        GetObjectResponse response;

        try
        {
            response = await this.client.GetObjectAsync(
                new GetObjectRequest
                {
                    BucketName = name,
                    Key = key,
                    ByteRange = range,
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        try
        {
            var length = response.ContentLength;

            return new ObjectStorageContent(
                response.ResponseStream,
                length,
                TotalLength(response.ContentRange, length),
                response.Headers.ContentType,
                ToDateTimeOffset(response.LastModified),
                response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private Task PutSingle(string name, string key, Stream content, string contentType, CancellationToken cancellationToken) =>
        this.client.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = name,
                Key = key,
                InputStream = content,
                ContentType = contentType,
                AutoCloseStream = false,
                UseChunkEncoding = false,
            },
            cancellationToken);

    private async Task PutMultipart(string name, string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var buffer = new byte[this.options.MultipartPartSizeMegabytes * Megabyte];
        var filled = await Fill(content, buffer, cancellationToken).ConfigureAwait(false);

        if (filled < buffer.Length)
        {
            using (var single = new MemoryStream(buffer, 0, filled, false))
            {
                await this.PutSingle(name, key, single, contentType, cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        var upload = await this.client.InitiateMultipartUploadAsync(
            new InitiateMultipartUploadRequest
            {
                BucketName = name,
                Key = key,
                ContentType = contentType,
            },
            cancellationToken).ConfigureAwait(false);

        try
        {
            var parts = new List<PartETag>();

            while (filled > 0)
            {
                using (var part = new MemoryStream(buffer, 0, filled, false))
                {
                    var response = await this.client.UploadPartAsync(
                        new UploadPartRequest
                        {
                            BucketName = name,
                            Key = key,
                            UploadId = upload.UploadId,
                            PartNumber = parts.Count + 1,
                            PartSize = filled,
                            InputStream = part,
                            UseChunkEncoding = false,
                        },
                        cancellationToken).ConfigureAwait(false);

                    parts.Add(new PartETag(parts.Count + 1, response.ETag));
                }

                filled = await Fill(content, buffer, cancellationToken).ConfigureAwait(false);
            }

            var complete = new CompleteMultipartUploadRequest
            {
                BucketName = name,
                Key = key,
                UploadId = upload.UploadId,
            };

            complete.AddPartETags(parts);

            await this.client.CompleteMultipartUploadAsync(complete, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await this.Abort(name, key, upload.UploadId).ConfigureAwait(false);
            throw;
        }
    }

    private async Task Abort(string name, string key, string uploadId)
    {
        try
        {
            await this.client.AbortMultipartUploadAsync(
                new AbortMultipartUploadRequest
                {
                    BucketName = name,
                    Key = key,
                    UploadId = uploadId,
                },
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (AmazonS3Exception)
        {
        }
    }
}
