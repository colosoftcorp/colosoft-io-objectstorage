namespace Colosoft.IO.ObjectStorage.Test;

public class HashingStreamTest
{
    [Fact]
    public async Task HashingStreamHashesWhatPassesThrough()
    {
        var content = RandomBytes((3 * 1024 * 1024) + 17);
        var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content)).ToLowerInvariant();

        using (var reading = new HashingStream(new MemoryStream(content, false), System.Security.Cryptography.HashAlgorithmName.SHA256, false))
        {
            await reading.CopyToAsync(Stream.Null);

            Assert.Equal(content.Length, reading.BytesTransferred);
            Assert.Equal(expected, reading.GetHashHex());
        }

        using var target = new MemoryStream();

        using (var writing = new HashingStream(target, System.Security.Cryptography.HashAlgorithmName.SHA256, true))
        {
            await new MemoryStream(content, false).CopyToAsync(writing);

            Assert.Equal(expected, writing.GetHashHex());
            Assert.Throws<InvalidOperationException>(() => writing.Write(new byte[] { 1 }, 0, 1));
        }

        Assert.Equal(content, target.ToArray());
    }

    private static byte[] RandomBytes(int length)
    {
        var content = new byte[length];
        new Random(17).NextBytes(content);

        return content;
    }
}
