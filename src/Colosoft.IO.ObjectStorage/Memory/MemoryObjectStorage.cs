using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage.Memory;

internal sealed class MemoryObjectStorage : IGlobalObjectStorage
{
    private readonly MemoryObjectStorageStore store;
    private readonly ObjectStorageOptions options;
    private readonly Func<string> bucket;

    public MemoryObjectStorage(MemoryObjectStorageStore store, ObjectStorageOptions options, IObjectStorageTenant tenant)
        : this(store, options, ObjectStorageEnvironment.TenantBucketProvider(options, tenant))
    {
    }

    internal MemoryObjectStorage(MemoryObjectStorageStore store, ObjectStorageOptions options, Func<string> bucket)
    {
        this.store = store;
        this.options = options;
        this.bucket = bucket;
    }

    public async Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        if (content == null)
        {
            throw new ArgumentNullException(nameof(content));
        }

        var objects = this.Ensure();

        using (var buffer = new MemoryStream())
        {
            await content.CopyToAsync(buffer, 81920, cancellationToken).ConfigureAwait(false);
            objects[key] = new MemoryObjectStorageStore.MemoryObject(buffer.ToArray(), contentType, DateTimeOffset.UtcNow);
        }
    }

    public Task<ObjectStorageContent?> OpenRead(string key, CancellationToken cancellationToken) =>
        this.OpenRead(key, 0, null, cancellationToken);

    public Task<ObjectStorageContent?> OpenRead(string key, long offset, long? length, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);
        ObjectStorageRange.Validate(offset, length);

        if (!(this.Objects() is { } objects) || !objects.TryGetValue(key, out var item))
        {
            return Task.FromResult<ObjectStorageContent?>(null);
        }

        var range = ObjectStorageRange.Resolve(offset, length, item.Content.LongLength);
        var stream = new MemoryStream(item.Content, (int)range.Offset, (int)range.Length, false);

        return Task.FromResult<ObjectStorageContent?>(
            new ObjectStorageContent(stream, range.Length, item.Content.LongLength, item.ContentType, item.LastModified, null));
    }

    public Task<ObjectStorageEntry?> Stat(string key, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        return Task.FromResult(
            this.Objects() is { } objects && objects.TryGetValue(key, out var item)
                ? new ObjectStorageEntry(key, item.Content.LongLength, item.LastModified, item.ContentType)
                : null);
    }

    public async Task<bool> CopyTo(string key, Stream destination, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        if (destination == null)
        {
            throw new ArgumentNullException(nameof(destination));
        }

        if (!(this.Objects() is { } objects) || !objects.TryGetValue(key, out var item))
        {
            return false;
        }

        await destination.WriteAsync(item.Content, 0, item.Content.Length, cancellationToken).ConfigureAwait(false);

        return true;
    }

    public Task Delete(string key, CancellationToken cancellationToken)
    {
        ObjectStorageKeys.Validate(key);

        this.Objects()?.TryRemove(key, out _);

        return Task.CompletedTask;
    }

    public async IAsyncEnumerable<ObjectStorageEntry> List(string prefix, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var objects = this.Objects();

        if (objects == null)
        {
            yield break;
        }

        foreach (var item in objects
            .Where(f => f.Key.StartsWith(prefix ?? string.Empty, StringComparison.Ordinal) && f.Key != ObjectStorageBuckets.EnvironmentMarkerKey)
            .OrderBy(f => f.Key, StringComparer.Ordinal)
            .ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();

            yield return new ObjectStorageEntry(item.Key, item.Value.Content.LongLength, item.Value.LastModified);
        }
    }

    public Task<bool> BelongsToEnvironment(CancellationToken cancellationToken) =>
        Task.FromResult(
            this.Objects() is { } objects
            && objects.TryGetValue(ObjectStorageBuckets.EnvironmentMarkerKey, out var marker)
            && ObjectStorageEnvironment.Matches(marker.Content, this.options.Environment!));

    private ConcurrentDictionary<string, MemoryObjectStorageStore.MemoryObject>? Objects() =>
        this.store.Buckets.TryGetValue(this.bucket(), out var objects) ? objects : null;

    private ConcurrentDictionary<string, MemoryObjectStorageStore.MemoryObject> Ensure()
    {
        var name = this.bucket();
        var objects = this.store.Buckets.GetOrAdd(name, _ => new ConcurrentDictionary<string, MemoryObjectStorageStore.MemoryObject>(StringComparer.Ordinal));
        var marker = objects.GetOrAdd(
            ObjectStorageBuckets.EnvironmentMarkerKey,
            _ => new MemoryObjectStorageStore.MemoryObject(ObjectStorageEnvironment.CreateMarker(this.options.Environment!), "text/plain", DateTimeOffset.UtcNow));

        if (!ObjectStorageEnvironment.Matches(marker.Content, this.options.Environment!))
        {
            throw ObjectStorageEnvironment.Mismatch(name, marker.Content, this.options.Environment!);
        }

        return objects;
    }
}
