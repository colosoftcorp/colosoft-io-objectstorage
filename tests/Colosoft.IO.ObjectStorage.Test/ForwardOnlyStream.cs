namespace Colosoft.IO.ObjectStorage.Test;

internal sealed class ForwardOnlyStream : Stream
{
    private readonly byte[] content;
    private readonly Action? onThreshold;
    private readonly long threshold;
    private int position;
    private bool notified;

    public ForwardOnlyStream(byte[] content, Action? onThreshold)
        : this(content, onThreshold, 0)
    {
    }

    public ForwardOnlyStream(byte[] content, Action? onThreshold, long threshold)
    {
        this.content = content;
        this.onThreshold = onThreshold;
        this.threshold = threshold;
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
        var read = Math.Min(Math.Min(count, 64 * 1024), this.content.Length - this.position);

        Array.Copy(this.content, this.position, buffer, offset, read);
        this.position += read;

        if (!this.notified && this.onThreshold != null && this.position >= this.threshold)
        {
            this.notified = true;
            this.onThreshold();
        }

        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(this.Read(buffer, offset, count));
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
