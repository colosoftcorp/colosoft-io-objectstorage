using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage.FileSystem;

internal sealed class BoundedReadStream : Stream
{
    private readonly Stream inner;
    private long remaining;

    public BoundedReadStream(Stream inner, long length)
    {
        this.inner = inner;
        this.remaining = length;
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = this.remaining <= 0 ? 0 : this.inner.Read(buffer, offset, (int)Math.Min(count, this.remaining));
        this.remaining -= read;

        return read;
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var read = this.remaining <= 0
            ? 0
            : await this.inner.ReadAsync(buffer, offset, (int)Math.Min(count, this.remaining), cancellationToken).ConfigureAwait(false);
        this.remaining -= read;

        return read;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
