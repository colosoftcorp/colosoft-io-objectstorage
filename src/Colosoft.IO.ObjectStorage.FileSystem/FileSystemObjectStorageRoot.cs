using System;

namespace Colosoft.IO.ObjectStorage.FileSystem;

public sealed class FileSystemObjectStorageRoot
{
    public FileSystemObjectStorageRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("A pasta raiz do object storage é obrigatória.", nameof(path));
        }

        this.Path = System.IO.Path.GetFullPath(path).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
    }

    public string Path { get; }
}
