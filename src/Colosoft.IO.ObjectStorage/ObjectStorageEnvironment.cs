using System;
using System.Text;

namespace Colosoft.IO.ObjectStorage;

public static class ObjectStorageEnvironment
{
    public static byte[] CreateMarker(string environment) =>
        Encoding.UTF8.GetBytes(environment ?? throw new ArgumentNullException(nameof(environment)));

    public static bool Matches(byte[]? marker, string environment) =>
        marker != null && string.Equals(Encoding.UTF8.GetString(marker).Trim(), environment, StringComparison.Ordinal);

    public static InvalidOperationException Mismatch(string bucket, byte[] marker, string environment) =>
        new InvalidOperationException(
            $"O bucket '{bucket}' pertence ao ambiente '{Encoding.UTF8.GetString(marker).Trim()}', e não ao ambiente '{environment}'. Confira o BucketPrefix.");

    public static string TenantBucket(ObjectStorageOptions options, IObjectStorageTenant tenant)
    {
        var organizationId = tenant.OrganizationId;

        if (string.IsNullOrWhiteSpace(organizationId))
        {
            throw new InvalidOperationException("Organização não identificada para acessar o object storage.");
        }

        return ObjectStorageBuckets.ForOrganization(options.BucketPrefix!, organizationId!);
    }

    public static Func<string> TenantBucketProvider(ObjectStorageOptions options, IObjectStorageTenant tenant) =>
        () => TenantBucket(options, tenant);
}
