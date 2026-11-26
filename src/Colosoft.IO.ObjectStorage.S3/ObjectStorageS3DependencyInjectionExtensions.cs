using Amazon;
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
        services.TryAddScoped<IObjectStorage>(f => new S3ObjectStorage(
            f.GetRequiredService<IAmazonS3>(),
            options,
            ObjectStorageEnvironment.TenantBucketProvider(options, f),
            f.GetRequiredService<S3BucketRegistry>()));
        services.TryAddSingleton<IGlobalObjectStorage>(f => new S3ObjectStorage(
            f.GetRequiredService<IAmazonS3>(),
            options,
            () => ObjectStorageBuckets.Global(options.BucketPrefix!),
            f.GetRequiredService<S3BucketRegistry>()));

        return services;
    }

    internal static IAmazonS3 CreateClient(ObjectStorageOptions options)
    {
        var config = CreateConfig(options);
        var credentials = CreateCredentials(options);

        return credentials == null
            ? new AmazonS3Client(config)
            : new AmazonS3Client(credentials, config);
    }

    internal static AmazonS3Config CreateConfig(ObjectStorageOptions options)
    {
        var config = new AmazonS3Config
        {
            ForcePathStyle = options.ForcePathStyle,
            Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };

        if (string.IsNullOrWhiteSpace(options.ServiceUrl))
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region);
        }
        else
        {
            config.ServiceURL = options.ServiceUrl;
            config.AuthenticationRegion = options.Region;
        }

        return config;
    }

    internal static AWSCredentials? CreateCredentials(ObjectStorageOptions options)
    {
        if (!options.HasStaticCredentials)
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(options.SessionToken)
            ? new BasicAWSCredentials(options.AccessKey, options.SecretKey)
            : new SessionAWSCredentials(options.AccessKey, options.SecretKey, options.SessionToken);
    }
}
