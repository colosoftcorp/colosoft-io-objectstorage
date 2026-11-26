using Microsoft.Extensions.DependencyInjection;

namespace Colosoft.IO.ObjectStorage.Test;

public sealed class MemoryObjectStorageTest : ObjectStorageContractTest
{
    private readonly Memory.MemoryObjectStorageStore store = new Memory.MemoryObjectStorageStore();

    protected override void Register(IServiceCollection services, ObjectStorageOptions options) =>
        services.AddSingleton(this.store).AddObjectStorageMemoryServices(options);
}

public sealed class FileSystemObjectStorageTest : ObjectStorageContractTest
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "colosoft-objectstorage-" + Guid.NewGuid().ToString("N"));

    public override void Dispose()
    {
        base.Dispose();

        if (Directory.Exists(this.root))
        {
            Directory.Delete(this.root, true);
        }
    }

    [Fact]
    public async Task KeysCannotEscapeTheBucketFolder()
    {
        var provider = new ServiceCollection()
            .AddSingleton<IObjectStorageTenant>(new Tenant())
            .AddObjectStorageFileSystemServices(new ObjectStorageOptions { BucketPrefix = "colosoft-test", Environment = "teste" }, this.root)
            .BuildServiceProvider();

        var storage = provider.CreateScope().ServiceProvider.GetRequiredService<IObjectStorage>();

        await Assert.ThrowsAsync<ArgumentException>(() => Put(storage, "../fora.bin", new byte[] { 1 }));
        Assert.False(File.Exists(Path.Combine(this.root, "fora.bin")));
    }

    protected override bool PersistsContentType => false;

    protected override void Register(IServiceCollection services, ObjectStorageOptions options) =>
        services.AddObjectStorageFileSystemServices(options, this.root);

    private sealed class Tenant : IObjectStorageTenant
    {
        public string? OrganizationId => "acme";
    }
}

public sealed class S3ObjectStorageTest : ObjectStorageContractTest
{
    public const string ServiceUrlVariable = "COLOSOFT_TEST_S3_URL";

    public S3ObjectStorageTest()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ServiceUrlVariable)))
        {
            this.Skipped = true;
        }
    }

    private bool Skipped { get; }

    [Fact]
    public void InvalidOptionsFailOnRegistration() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddObjectStorageS3Services(new ObjectStorageOptions { Enabled = true }));

    protected override void Register(IServiceCollection services, ObjectStorageOptions options)
    {
        Skip.If(this.Skipped, $"Defina {ServiceUrlVariable} para rodar contra um S3 real.");

        services.AddObjectStorageS3Services(options);
    }
}
