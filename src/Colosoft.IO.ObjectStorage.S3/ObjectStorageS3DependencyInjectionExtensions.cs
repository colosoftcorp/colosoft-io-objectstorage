using Amazon.Runtime;
using Amazon.S3;
using Colosoft.IO.ObjectStorage;
using Colosoft.IO.ObjectStorage.S3;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;

namespace Microsoft.Extensions.DependencyInjection;

public static class ObjectStorageS3DependencyInjectionExtensions
{
    public static IServiceCollection AddObjectStorageS3Services(this IServiceCollection services, ObjectStorageOptions options)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        options.Validate();

        services.TryAddSingleton(options);
        services.TryAddSingleton<S3BucketRegistry>();
        services.TryAddSingleton<IAmazonS3>(_ => CreateClient(options));
        services.TryAddScoped<IObjectStorage, S3ObjectStorage>();
        services.TryAddSingleton<IGlobalObjectStorage>(f => new S3ObjectStorage(
            f.GetRequiredService<IAmazonS3>(),
            options,
            () => ObjectStorageBuckets.Global(options.BucketPrefix!),
            f.GetRequiredService<S3BucketRegistry>()));

        return services;
    }

    internal static IAmazonS3 CreateClient(ObjectStorageOptions options) =>
        new AmazonS3Client(
            new BasicAWSCredentials(options.AccessKey, options.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = options.ServiceUrl,
                ForcePathStyle = options.ForcePathStyle,
                AuthenticationRegion = options.Region,
                Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });
}
