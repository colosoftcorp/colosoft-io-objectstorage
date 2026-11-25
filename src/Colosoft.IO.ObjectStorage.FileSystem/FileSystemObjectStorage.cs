using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage.FileSystem;

internal sealed class FileSystemObjectStorage : IGlobalObjectStorage
{
    private const int BufferSize = 81920;

    private readonly FileSystemObjectStorageRoot root;
    private readonly ObjectStorageOptions options;
    private readonly Func<string> bucket;

    public FileSystemObjectStorage(FileSystemObjectStorageRoot root, ObjectStorageOptions options, IObjectStorageTenant tenant)
        : this(root, options, ObjectStorageEnvironment.TenantBucketProvider(options, tenant))
    {
    }

    internal FileSystemObjectStorage(FileSystemObjectStorageRoot root, ObjectStorageOptions options, Func<string> bucket)
    {
        this.root = root;
        this.options = options;
        this.bucket = bucket;
    }

    public async Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        if (content == null)
        {
            throw new ArgumentNullException(nameof(content));
        }

        var directory = this.Ensure();
        var file = this.PathOf(directory, key);
        var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        try
        {
            using (var target = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, true))
            {
                await content.CopyToAsync(target, BufferSize, cancellationToken).ConfigureAwait(false);
            }

            if (File.Exists(file))
            {
                File.Replace(temporary, file, null);
            }
            else
            {
                File.Move(temporary, file);
            }
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public async Task<byte[]?> Get(string key, CancellationToken cancellationToken)
    {
        using (var content = new MemoryStream())
        {
            return await this.CopyTo(key, content, cancellationToken).ConfigureAwait(false) ? content.ToArray() : null;
        }
    }

    public async Task<bool> CopyTo(string key, Stream destination, CancellationToken cancellationToken)
    {
        if (destination == null)
        {
            throw new ArgumentNullException(nameof(destination));
        }

        var file = this.PathOf(this.BucketDirectory(), key);

        if (!File.Exists(file))
        {
            return false;
        }

        using (var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, true))
        {
            await source.CopyToAsync(destination, BufferSize, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    public Task Delete(string key, CancellationToken cancellationToken)
    {
        var file = this.PathOf(this.BucketDirectory(), key);

        if (File.Exists(file))
        {
            File.Delete(file);
        }

        return Task.CompletedTask;
    }

    public async IAsyncEnumerable<ObjectStorageEntry> List(string prefix, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var directory = this.BucketDirectory();

        if (!Directory.Exists(directory))
        {
            yield break;
        }

        var files = Directory
            .EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Select(f => (File: f, Key: f.Substring(directory.Length + 1).Replace(Path.DirectorySeparatorChar, '/')))
            .Where(f => f.Key != ObjectStorageBuckets.EnvironmentMarkerKey
                && !f.Key.EndsWith(".tmp", StringComparison.Ordinal)
                && f.Key.StartsWith(prefix ?? string.Empty, StringComparison.Ordinal))
            .OrderBy(f => f.Key, StringComparer.Ordinal)
            .ToList();

        foreach (var (file, key) in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();

            var info = new FileInfo(file);

            if (info.Exists)
            {
                yield return new ObjectStorageEntry(key, info.Length, new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero));
            }
        }
    }

    public Task<bool> BelongsToEnvironment(CancellationToken cancellationToken)
    {
        var marker = Path.Combine(this.BucketDirectory(), ObjectStorageBuckets.EnvironmentMarkerKey);

        return Task.FromResult(File.Exists(marker) && ObjectStorageEnvironment.Matches(File.ReadAllBytes(marker), this.options.Environment!));
    }

    private string BucketDirectory() => Path.Combine(this.root.Path, this.bucket());

    private string PathOf(string directory, string key)
    {
        ObjectStorageKeys.Validate(key);

        var file = Path.GetFullPath(Path.Combine(directory, key.Replace('/', Path.DirectorySeparatorChar)));

        if (!file.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Chave de objeto inválida: '{key}'.", nameof(key));
        }

        return file;
    }

    private string Ensure()
    {
        var name = this.bucket();
        var directory = Path.Combine(this.root.Path, name);
        var marker = Path.Combine(directory, ObjectStorageBuckets.EnvironmentMarkerKey);

        Directory.CreateDirectory(directory);

        if (!File.Exists(marker))
        {
            File.WriteAllBytes(marker, ObjectStorageEnvironment.CreateMarker(this.options.Environment!));

            return directory;
        }

        var content = File.ReadAllBytes(marker);

        if (!ObjectStorageEnvironment.Matches(content, this.options.Environment!))
        {
            throw ObjectStorageEnvironment.Mismatch(name, content, this.options.Environment!);
        }

        return directory;
    }
}
