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

        Assert.Equal(content, await Read(storage, "pasta/a/arquivo.bin"));
        Assert.True(await storage.BelongsToEnvironment(CancellationToken.None));

        var listed = await ToList(storage.List("pasta/", CancellationToken.None));

        Assert.Equal("pasta/a/arquivo.bin", Assert.Single(listed).Key);
        Assert.Equal(content.Length, listed[0].Length);
        Assert.Empty(await ToList(storage.List("outra/", CancellationToken.None)));

        await storage.Delete("pasta/a/arquivo.bin", CancellationToken.None);

        Assert.Null(await Read(storage, "pasta/a/arquivo.bin"));
        Assert.Empty(await ToList(storage.List(string.Empty, CancellationToken.None)));
    }

    [SkippableFact]
    public async Task PutReplacesTheContent()
    {
        var storage = this.Storage("teste");

        await Put(storage, "chave", new byte[] { 1, 2, 3 });
        await Put(storage, "chave", new byte[] { 4, 5 });

        Assert.Equal(new byte[] { 4, 5 }, await Read(storage, "chave"));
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

        Assert.Null(await Read(storage, "nao-existe"));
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

        Assert.Null(await Read(global, "compartilhada"));

        await Put(global, "compartilhada", new byte[] { 2 });

        Assert.Equal(new byte[] { 1 }, await Read(organization, "compartilhada"));
        Assert.Equal(new byte[] { 2 }, await Read(global, "compartilhada"));

        await global.Delete("compartilhada", CancellationToken.None);
    }

    [SkippableFact]
    public async Task OpenReadStreamsTheContentWithItsMetadata()
    {
        var storage = this.Storage("teste");
        var content = Bytes(2 * 1024 * 1024, 3);

        using (var stream = new MemoryStream(content, false))
        {
            await storage.Put("foto.png", stream, "image/png", CancellationToken.None);
        }

        await using (var read = await storage.OpenRead("foto.png", CancellationToken.None))
        {
            Assert.NotNull(read);
            Assert.Equal(content.Length, read!.Length);
            Assert.Equal(content.Length, read.TotalLength);

            if (this.PersistsContentType)
            {
                Assert.Equal("image/png", read.ContentType);
            }

            using var copy = new MemoryStream();
            await read.Stream.CopyToAsync(copy);

            Assert.Equal(content, copy.ToArray());
        }

        var entry = await storage.Stat("foto.png", CancellationToken.None);

        Assert.NotNull(entry);
        Assert.Equal(content.Length, entry!.Length);
        Assert.Null(await storage.Stat("nao-existe", CancellationToken.None));
        Assert.Null(await storage.OpenRead("nao-existe", CancellationToken.None));
        Assert.Null(await storage.OpenRead("nao-existe", 10, 5, CancellationToken.None));
    }

    [SkippableFact]
    public async Task OpenReadReturnsTheRequestedRange()
    {
        var storage = this.Storage("teste");
        var content = Bytes(1000, 5);

        await Put(storage, "faixa.bin", content);

        Assert.Equal(content[..100], await ReadRange(storage, "faixa.bin", 0, 100));
        Assert.Equal(content[250..300], await ReadRange(storage, "faixa.bin", 250, 50));
        Assert.Equal(content[900..], await ReadRange(storage, "faixa.bin", 900, null));
        Assert.Equal(content[990..], await ReadRange(storage, "faixa.bin", 990, 500));
        Assert.Empty(await ReadRange(storage, "faixa.bin", 1000, null));
        Assert.Empty(await ReadRange(storage, "faixa.bin", 5000, 10));
        Assert.Empty(await ReadRange(storage, "faixa.bin", 10, 0));

        await using var range = await storage.OpenRead("faixa.bin", 250, 50, CancellationToken.None);

        Assert.Equal(50, range!.Length);
        Assert.Equal(1000, range.TotalLength);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => storage.OpenRead("faixa.bin", -1, null, CancellationToken.None));
    }

    [SkippableFact]
    public async Task PartialReadsReleaseTheContentWhenDisposed()
    {
        var storage = this.Storage("teste");
        var content = Bytes(4 * 1024 * 1024, 7);

        await Put(storage, "parcial.bin", content);

        for (var i = 0; i < 40; i++)
        {
            await using var read = await storage.OpenRead("parcial.bin", CancellationToken.None);
            var buffer = new byte[16];

            Assert.Equal(16, await read!.Stream.ReadAsync(buffer, 0, buffer.Length));
            Assert.Equal(content[..16], buffer);
        }

        Assert.Equal(content, await Read(storage, "parcial.bin"));
    }

    [SkippableTheory]
    [InlineData(3 * 1024 * 1024)]
    [InlineData((12 * 1024 * 1024) + 123)]
    public async Task PutAcceptsStreamsWithoutKnownLength(int length)
    {
        var storage = this.Storage("teste");
        var content = Bytes(length, 11);

        using (var stream = new ForwardOnlyStream(content, null))
        {
            await storage.Put("sem-tamanho.bin", stream, "application/octet-stream", CancellationToken.None);
        }

        Assert.Equal(content, await Read(storage, "sem-tamanho.bin"));
        Assert.Equal(length, (await storage.Stat("sem-tamanho.bin", CancellationToken.None))!.Length);
    }

    [SkippableFact]
    public async Task CancelledPutDoesNotLeaveTheObject()
    {
        var storage = this.Storage("teste");
        using var cancellation = new CancellationTokenSource();
        using var stream = new ForwardOnlyStream(Bytes(12 * 1024 * 1024, 13), () => cancellation.Cancel(), 6 * 1024 * 1024);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storage.Put("cancelado.bin", stream, "application/octet-stream", cancellation.Token));

        Assert.Null(await storage.Stat("cancelado.bin", CancellationToken.None));
    }

    protected virtual bool PersistsContentType => true;

    protected abstract void Register(IServiceCollection services, ObjectStorageOptions options);

    protected static async Task Put(IObjectStorage storage, string key, byte[] content)
    {
        using var stream = new MemoryStream(content, false);
        await storage.Put(key, stream, "application/octet-stream", CancellationToken.None);
    }

    protected static async Task<byte[]?> Read(IObjectStorage storage, string key)
    {
        await using var content = await storage.OpenRead(key, CancellationToken.None);

        return content == null ? null : await content.ToArray(CancellationToken.None);
    }

    private static byte[] Bytes(int length, int seed)
    {
        var content = new byte[length];
        new Random(seed).NextBytes(content);

        return content;
    }

    private static async Task<byte[]> ReadRange(IObjectStorage storage, string key, long offset, long? length)
    {
        await using var content = await storage.OpenRead(key, offset, length, CancellationToken.None);

        return await content!.ToArray(CancellationToken.None);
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
                MultipartThresholdMegabytes = 5,
                MultipartPartSizeMegabytes = 5,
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
