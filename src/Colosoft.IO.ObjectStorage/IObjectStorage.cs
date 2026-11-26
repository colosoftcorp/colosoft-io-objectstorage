using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage;

public interface IObjectStorage
{
    Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken);

    Task<ObjectStorageContent?> OpenRead(string key, CancellationToken cancellationToken);

    Task<ObjectStorageContent?> OpenRead(string key, long offset, long? length, CancellationToken cancellationToken);

    Task<ObjectStorageEntry?> Stat(string key, CancellationToken cancellationToken);

    Task<bool> CopyTo(string key, Stream destination, CancellationToken cancellationToken);

    Task Delete(string key, CancellationToken cancellationToken);

    IAsyncEnumerable<ObjectStorageEntry> List(string prefix, CancellationToken cancellationToken);

    Task<bool> BelongsToEnvironment(CancellationToken cancellationToken);
}
