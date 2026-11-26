using Colosoft.IO.ObjectStorage;
using Colosoft.IO.ObjectStorage.FileSystem;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;

namespace Microsoft.Extensions.DependencyInjection;

public static class ObjectStorageFileSystemDependencyInjectionExtensions
{
    public static IServiceCollection AddObjectStorageFileSystemServices(this IServiceCollection services, ObjectStorageOptions options, string rootPath)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        options.ValidateLocation();

        var root = new FileSystemObjectStorageRoot(rootPath);

        services.TryAddSingleton(options);
        services.TryAddSingleton(root);
        services.TryAddScoped<IObjectStorage>(f => new FileSystemObjectStorage(
            root,
            options,
            ObjectStorageEnvironment.TenantBucketProvider(options, f)));
        services.TryAddSingleton<IGlobalObjectStorage>(_ => new FileSystemObjectStorage(
            root,
            options,
            () => ObjectStorageBuckets.Global(options.BucketPrefix!)));

        return services;
    }
}
