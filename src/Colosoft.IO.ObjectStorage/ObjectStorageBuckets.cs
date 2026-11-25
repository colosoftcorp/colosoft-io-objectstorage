using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Colosoft.IO.ObjectStorage;

public static class ObjectStorageBuckets
{
    public const int PrefixMaxLength = 40;

    public const int NameMaxLength = 63;

    public const int HashLength = 20;

    public const string EnvironmentMarkerKey = ".environment";

    public const string GlobalName = "global";

    private static readonly Regex NamePattern = new Regex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static bool IsValidPrefix(string? prefix) =>
        !string.IsNullOrEmpty(prefix)
        && prefix!.Length <= PrefixMaxLength
        && NamePattern.IsMatch(prefix);

    public static string ForOrganization(string prefix, string organizationId)
    {
        EnsurePrefix(prefix);

        if (string.IsNullOrWhiteSpace(organizationId))
        {
            throw new ArgumentException("Organização não informada.", nameof(organizationId));
        }

        var organization = organizationId.Trim().ToLowerInvariant();
        var name = $"{prefix}-{organization}";

        return name.Length <= NameMaxLength && NamePattern.IsMatch(organization) && organization != GlobalName
            ? name
            : $"{prefix}-{Hash(organization)}";
    }

    public static string Global(string prefix)
    {
        EnsurePrefix(prefix);

        return $"{prefix}-{GlobalName}";
    }

    internal static string Sha256(byte[] content)
    {
        using (var sha = SHA256.Create())
        {
            return string.Concat(sha.ComputeHash(content).Select(f => f.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    private static void EnsurePrefix(string prefix)
    {
        if (!IsValidPrefix(prefix))
        {
            throw new ArgumentException("Prefixo de bucket inválido.", nameof(prefix));
        }
    }

    private static string Hash(string organization) =>
        Sha256(Encoding.UTF8.GetBytes(organization)).Substring(0, HashLength);
}
