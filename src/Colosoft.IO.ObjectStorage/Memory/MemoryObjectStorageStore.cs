using System;
using System.Collections.Concurrent;

namespace Colosoft.IO.ObjectStorage.Memory;

public sealed class MemoryObjectStorageStore
{
    internal ConcurrentDictionary<string, ConcurrentDictionary<string, MemoryObject>> Buckets { get; } =
        new ConcurrentDictionary<string, ConcurrentDictionary<string, MemoryObject>>(StringComparer.Ordinal);

    internal sealed class MemoryObject
    {
        public MemoryObject(byte[] content, string? contentType, DateTimeOffset lastModified)
        {
            this.Content = content;
            this.ContentType = contentType;
            this.LastModified = lastModified;
        }

        public byte[] Content { get; }

        public string? ContentType { get; }

        public DateTimeOffset LastModified { get; }
    }
}
