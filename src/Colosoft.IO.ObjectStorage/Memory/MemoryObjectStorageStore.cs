using System;
using System.Collections.Concurrent;

namespace Colosoft.IO.ObjectStorage.Memory;

public sealed class MemoryObjectStorageStore
{
    internal ConcurrentDictionary<string, ConcurrentDictionary<string, MemoryObject>> Buckets { get; } =
        new ConcurrentDictionary<string, ConcurrentDictionary<string, MemoryObject>>(StringComparer.Ordinal);

    internal sealed class MemoryObject
    {
        public MemoryObject(byte[] content, DateTimeOffset lastModified)
        {
            this.Content = content;
            this.LastModified = lastModified;
        }

        public byte[] Content { get; }

        public DateTimeOffset LastModified { get; }
    }
}
