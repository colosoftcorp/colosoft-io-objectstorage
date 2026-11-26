using Microsoft.Extensions.DependencyInjection;

namespace Colosoft.IO.ObjectStorage.Test;

public sealed class GlobalOnlyRegistrationTest : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"colosoft-objectstorage-{Guid.NewGuid():N}");

    public static TheoryData<string> Implementations => new TheoryData<string> { "memory", "filesystem", "s3" };

    private static ObjectStorageOptions Options(bool s3) =>
        new ObjectStorageOptions
        {
            Enabled = true,
            ServiceUrl = s3 ? "http://localhost:1" : null,
            AccessKey = s3 ? "chave" : null,
            SecretKey = s3 ? "segredo" : null,
            BucketPrefix = "colosoft-test",
            Environment = "teste",
        };

    [Theory]
    [MemberData(nameof(Implementations))]
    public async Task BuildsWithoutTenantAndFailsOnlyWhenTheTenantStorageIsUsed(string implementation)
    {
        using var provider = this.Register(new ServiceCollection(), implementation)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.NotNull(provider.GetRequiredService<IGlobalObjectStorage>());

        using var scope = provider.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<IObjectStorage>();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => storage.OpenRead("chave", CancellationToken.None));
        Assert.Contains(nameof(IObjectStorageTenant), exception.Message, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (Directory.Exists(this.root))
        {
            Directory.Delete(this.root, true);
        }
    }

    private IServiceCollection Register(IServiceCollection services, string implementation) =>
        implementation switch
        {
            "memory" => services.AddObjectStorageMemoryServices(Options(false)),
            "filesystem" => services.AddObjectStorageFileSystemServices(Options(false), this.root),
            _ => services.AddObjectStorageS3Services(Options(true)),
        };
}
