using Microsoft.Extensions.DependencyInjection;

namespace Colosoft.IO.ObjectStorage.Test;

public abstract class ObjectStorageContractTest : IDisposable
{
    private readonly List<ServiceProvider> providers = new List<ServiceProvider>();

    protected string Organization { get; } = $"teste{Guid.NewGuid():N}"[..20];

    public virtual void Dispose()
    {
        foreach (var provider in this.providers)
        {
            provider.Dispose();
        }
    }

    [SkippableFact]
    public async Task PutGetListAndDeleteRoundTrip()
    {
        var storage = this.Storage("teste");
        var content = Enumerable.Range(0, 3 * 1024 * 1024).Select(f => (byte)(f % 251)).ToArray();

        using (var stream = new MemoryStream(content, false))
        {
            await storage.Put("pasta/a/arquivo.bin", stream, "application/octet-stream", CancellationToken.None);
        }

        Assert.Equal(content, await storage.Get("pasta/a/arquivo.bin", CancellationToken.None));
        Assert.True(await storage.BelongsToEnvironment(CancellationToken.None));

        var listed = await ToList(storage.List("pasta/", CancellationToken.None));

        Assert.Equal("pasta/a/arquivo.bin", Assert.Single(listed).Key);
        Assert.Equal(content.Length, listed[0].Length);
        Assert.Empty(await ToList(storage.List("outra/", CancellationToken.None)));

        await storage.Delete("pasta/a/arquivo.bin", CancellationToken.None);

        Assert.Null(await storage.Get("pasta/a/arquivo.bin", CancellationToken.None));
        Assert.Empty(await ToList(storage.List(string.Empty, CancellationToken.None)));
    }

    [SkippableFact]
    public async Task PutReplacesTheContent()
    {
        var storage = this.Storage("teste");

        await Put(storage, "chave", new byte[] { 1, 2, 3 });
        await Put(storage, "chave", new byte[] { 4, 5 });

        Assert.Equal(new byte[] { 4, 5 }, await storage.Get("chave", CancellationToken.None));
    }

    [SkippableFact]
    public async Task CopyToStreamsTheContent()
    {
        var storage = this.Storage("teste");
        var content = Enumerable.Range(0, 1024 * 1024).Select(f => (byte)(f % 7)).ToArray();

        await Put(storage, "modelo.onnx", content);

        using var copy = new MemoryStream();

        Assert.True(await storage.CopyTo("modelo.onnx", copy, CancellationToken.None));
        Assert.Equal(content, copy.ToArray());
        Assert.False(await storage.CopyTo("inexistente", new MemoryStream(), CancellationToken.None));
    }

    [SkippableFact]
    public async Task MissingBucketBehavesAsEmpty()
    {
        var storage = this.Storage("teste");

        Assert.Null(await storage.Get("nao-existe", CancellationToken.None));
        Assert.Empty(await ToList(storage.List(string.Empty, CancellationToken.None)));
        Assert.False(await storage.BelongsToEnvironment(CancellationToken.None));

        await storage.Delete("nao-existe", CancellationToken.None);
    }

    [SkippableFact]
    public async Task BucketOfAnotherEnvironmentIsRejected()
    {
        await Put(this.Storage("ambiente-a"), "x", new byte[] { 1 });

        var other = this.Storage("ambiente-b");

        Assert.False(await other.BelongsToEnvironment(CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Put(other, "y", new byte[] { 2 }));
    }

    [SkippableFact]
    public async Task OrganizationsAndGlobalStorageAreIsolated()
    {
        var provider = this.Provider("teste", this.Organization);
        var organization = provider.CreateScope().ServiceProvider.GetRequiredService<IObjectStorage>();
        var global = provider.GetRequiredService<IGlobalObjectStorage>();

        await Put(organization, "compartilhada", new byte[] { 1 });

        Assert.Null(await global.Get("compartilhada", CancellationToken.None));

        await Put(global, "compartilhada", new byte[] { 2 });

        Assert.Equal(new byte[] { 1 }, await organization.Get("compartilhada", CancellationToken.None));
        Assert.Equal(new byte[] { 2 }, await global.Get("compartilhada", CancellationToken.None));

        await global.Delete("compartilhada", CancellationToken.None);
    }

    protected abstract void Register(IServiceCollection services, ObjectStorageOptions options);

    protected static async Task Put(IObjectStorage storage, string key, byte[] content)
    {
        using var stream = new MemoryStream(content, false);
        await storage.Put(key, stream, "application/octet-stream", CancellationToken.None);
    }

    private static async Task<List<ObjectStorageEntry>> ToList(IAsyncEnumerable<ObjectStorageEntry> entries)
    {
        var result = new List<ObjectStorageEntry>();

        await foreach (var entry in entries)
        {
            result.Add(entry);
        }

        return result;
    }

    private IObjectStorage Storage(string environment) =>
        this.Provider(environment, this.Organization).CreateScope().ServiceProvider.GetRequiredService<IObjectStorage>();

    private ServiceProvider Provider(string environment, string organization)
    {
        var services = new ServiceCollection().AddSingleton<IObjectStorageTenant>(new FixedTenant(organization));

        this.Register(
            services,
            new ObjectStorageOptions
            {
                Enabled = true,
                ServiceUrl = Environment.GetEnvironmentVariable(S3ObjectStorageTest.ServiceUrlVariable) ?? "http://localhost:8333",
                AccessKey = Environment.GetEnvironmentVariable("COLOSOFT_TEST_S3_ACCESS_KEY") ?? "colosoft",
                SecretKey = Environment.GetEnvironmentVariable("COLOSOFT_TEST_S3_SECRET_KEY") ?? "colosoft-test-secret",
                BucketPrefix = "colosoft-test",
                Environment = environment,
            });

        var provider = services.BuildServiceProvider();

        this.providers.Add(provider);

        return provider;
    }

    private sealed class FixedTenant : IObjectStorageTenant
    {
        public FixedTenant(string organizationId)
        {
            this.OrganizationId = organizationId;
        }

        public string? OrganizationId { get; }
    }
}
