using System;

namespace Colosoft.IO.ObjectStorage;

public static class ObjectStorageKeys
{
    public static void Validate(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("A chave do objeto não pode ser vazia.", nameof(key));
        }

        if (key.StartsWith("/", StringComparison.Ordinal) || key.Contains("\\") || key.Split('/') is var segments && Array.Exists(segments, f => f == ".." || f == "."))
        {
            throw new ArgumentException($"Chave de objeto inválida: '{key}'.", nameof(key));
        }
    }
}
