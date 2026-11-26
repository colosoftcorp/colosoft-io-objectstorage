using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage;

public sealed class ObjectStorageContent : IDisposable, IAsyncDisposable
{
    private readonly IDisposable? owner;
    private bool disposed;

    public ObjectStorageContent(Stream stream, long length, long totalLength, string? contentType, DateTimeOffset lastModified, IDisposable? owner)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        if (totalLength < length)
        {
            throw new ArgumentOutOfRangeException(nameof(totalLength));
        }

        this.Stream = stream ?? throw new ArgumentNullException(nameof(stream));
        this.Length = length;
        this.TotalLength = totalLength;
        this.ContentType = contentType;
        this.LastModified = lastModified;
        this.owner = owner;
    }

    public Stream Stream { get; }

    public long Length { get; }

    public long TotalLength { get; }

    public string? ContentType { get; }

    public DateTimeOffset LastModified { get; }

    public async Task<byte[]> ToArray(CancellationToken cancellationToken)
    {
        if (this.Length > int.MaxValue)
        {
            throw new InvalidOperationException($"O conteúdo tem {this.Length} bytes, acima do limite de um byte[]; leia pelo {nameof(this.Stream)}.");
        }

        var content = new byte[this.Length];
        var offset = 0;

        while (offset < content.Length)
        {
            var read = await this.Stream.ReadAsync(content, offset, content.Length - offset, cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                throw new InvalidDataException($"O conteúdo terminou com {offset} de {content.Length} bytes.");
            }

            offset += read;
        }

        return content;
    }

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }

        this.disposed = true;
        this.Stream.Dispose();
        this.owner?.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (this.disposed)
        {
            return;
        }

        this.disposed = true;
#if NET8_0_OR_GREATER
        await this.Stream.DisposeAsync().ConfigureAwait(false);
#else
        this.Stream.Dispose();
        await Task.CompletedTask.ConfigureAwait(false);
#endif
        this.owner?.Dispose();
    }
}
