using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage;

public sealed class HashingStream : Stream
{
    private readonly Stream inner;
    private readonly bool leaveOpen;
    private readonly IncrementalHash hash;
    private string? result;

    public HashingStream(Stream inner, HashAlgorithmName algorithm, bool leaveOpen)
    {
        this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
        this.leaveOpen = leaveOpen;
        this.hash = IncrementalHash.CreateHash(algorithm);
    }

    public long BytesTransferred { get; private set; }

    public override bool CanRead => this.inner.CanRead;

    public override bool CanSeek => false;

    public override bool CanWrite => this.inner.CanWrite;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => this.BytesTransferred;
        set => throw new NotSupportedException();
    }

    public string GetHashHex()
    {
        if (this.result == null)
        {
            var bytes = this.hash.GetHashAndReset();
            var text = new char[bytes.Length * 2];

            for (var i = 0; i < bytes.Length; i++)
            {
                text[i * 2] = Hex(bytes[i] >> 4);
                text[(i * 2) + 1] = Hex(bytes[i] & 0xF);
            }

            this.result = new string(text);
        }

        return this.result;
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        this.Append(buffer, offset, this.inner.Read(buffer, offset, count));

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        this.Append(buffer, offset, await this.inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false));

    public override void Write(byte[] buffer, int offset, int count)
    {
        this.EnsureOpen();
        this.inner.Write(buffer, offset, count);
        this.Append(buffer, offset, count);
    }

    public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        this.EnsureOpen();
        await this.inner.WriteAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
        this.Append(buffer, offset, count);
    }

    public override void Flush() => this.inner.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) => this.inner.FlushAsync(cancellationToken);

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.hash.Dispose();

            if (!this.leaveOpen)
            {
                this.inner.Dispose();
            }
        }

        base.Dispose(disposing);
    }

    private static char Hex(int value) => (char)(value < 10 ? '0' + value : 'a' + value - 10);

    private void EnsureOpen()
    {
        if (this.result != null)
        {
            throw new InvalidOperationException("O hash já foi calculado; o stream não pode mais ser usado.");
        }
    }

    private int Append(byte[] buffer, int offset, int count)
    {
        if (count > 0)
        {
            this.EnsureOpen();
            this.hash.AppendData(buffer, offset, count);
            this.BytesTransferred += count;
        }

        return count;
    }
}
