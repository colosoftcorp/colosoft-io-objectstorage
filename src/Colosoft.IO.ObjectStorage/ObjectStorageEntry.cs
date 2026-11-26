using System;

namespace Colosoft.IO.ObjectStorage;

public sealed class ObjectStorageEntry
{
    public ObjectStorageEntry(string key, long length, DateTimeOffset lastModified)
        : this(key, length, lastModified, null)
    {
    }

    public ObjectStorageEntry(string key, long length, DateTimeOffset lastModified, string? contentType)
    {
        this.Key = key ?? throw new ArgumentNullException(nameof(key));
        this.Length = length;
        this.LastModified = lastModified;
        this.ContentType = contentType;
    }

    public string Key { get; }

    public long Length { get; }

    public DateTimeOffset LastModified { get; }

    public string? ContentType { get; }
}
