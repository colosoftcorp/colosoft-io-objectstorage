using Colosoft.IO.ObjectStorage.Memory;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;

namespace Microsoft.Extensions.DependencyInjection;

public static class ObjectStorageMemoryDependencyInjectionExtensions
{
    public static IServiceCollection AddObjectStorageMemoryServices(this IServiceCollection services, Colosoft.IO.ObjectStorage.ObjectStorageOptions options)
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

        services.TryAddSingleton(options);
        services.TryAddSingleton<MemoryObjectStorageStore>();
        services.TryAddScoped<Colosoft.IO.ObjectStorage.IObjectStorage>(f => new MemoryObjectStorage(
            f.GetRequiredService<MemoryObjectStorageStore>(),
            options,
            Colosoft.IO.ObjectStorage.ObjectStorageEnvironment.TenantBucketProvider(options, f)));
        services.TryAddSingleton<Colosoft.IO.ObjectStorage.IGlobalObjectStorage>(f => new MemoryObjectStorage(
            f.GetRequiredService<MemoryObjectStorageStore>(),
            options,
            () => Colosoft.IO.ObjectStorage.ObjectStorageBuckets.Global(options.BucketPrefix!)));

        return services;
    }
}
