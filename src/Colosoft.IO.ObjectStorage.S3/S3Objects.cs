using Amazon.S3;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace Colosoft.IO.ObjectStorage.S3;

internal static class S3Objects
{
    private const int BufferSize = 81920;

    public static async Task<byte[]?> Read(IAmazonS3 client, string bucket, string key, CancellationToken cancellationToken)
    {
        using (var content = new MemoryStream())
        {
            return await CopyTo(client, bucket, key, content, cancellationToken).ConfigureAwait(false)
                ? content.ToArray()
                : null;
        }
    }

    public static async Task<bool> CopyTo(IAmazonS3 client, string bucket, string key, Stream destination, CancellationToken cancellationToken)
    {
        try
        {
            using (var response = await client.GetObjectAsync(bucket, key, cancellationToken).ConfigureAwait(false))
            {
                await response.ResponseStream.CopyToAsync(destination, BufferSize, cancellationToken).ConfigureAwait(false);
            }

            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}
