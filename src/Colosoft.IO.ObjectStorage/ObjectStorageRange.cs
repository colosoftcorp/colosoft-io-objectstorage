using System;

namespace Colosoft.IO.ObjectStorage;

public readonly struct ObjectStorageRange
{
    private ObjectStorageRange(long offset, long length)
    {
        this.Offset = offset;
        this.Length = length;
    }

    public long Offset { get; }

    public long Length { get; }

    public static void Validate(long offset, long? length)
    {
        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "O início da faixa não pode ser negativo.");
        }

        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "O tamanho da faixa não pode ser negativo.");
        }
    }

    public static ObjectStorageRange Resolve(long offset, long? length, long totalLength)
    {
        Validate(offset, length);

        if (offset >= totalLength)
        {
            return new ObjectStorageRange(totalLength, 0);
        }

        var available = totalLength - offset;

        return new ObjectStorageRange(offset, length.HasValue ? Math.Min(length.Value, available) : available);
    }
}
