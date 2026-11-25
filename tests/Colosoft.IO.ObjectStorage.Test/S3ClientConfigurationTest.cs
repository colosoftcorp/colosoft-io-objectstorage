using Amazon;
using Amazon.Runtime;
using Microsoft.Extensions.DependencyInjection;

namespace Colosoft.IO.ObjectStorage.Test;

public class S3ClientConfigurationTest
{
    private static ObjectStorageOptions Options(string? serviceUrl, string? accessKey, string? secretKey) =>
        new ObjectStorageOptions
        {
            Enabled = true,
            ServiceUrl = serviceUrl,
            AccessKey = accessKey,
            SecretKey = secretKey,
            ForcePathStyle = serviceUrl != null,
            Region = "sa-east-1",
            BucketPrefix = "colosoft-test",
            Environment = "teste",
        };

    [Fact]
    public void UsesTheSdkCredentialChainWithoutKeys()
    {
        var options = Options(serviceUrl: null, accessKey: null, secretKey: null);

        options.Validate();

        Assert.Null(ObjectStorageS3DependencyInjectionExtensions.CreateCredentials(options));
        Assert.NotNull(ObjectStorageS3DependencyInjectionExtensions.CreateClient(options));
    }

    [Fact]
    public void UsesStaticKeys()
    {
        var credentials = ObjectStorageS3DependencyInjectionExtensions.CreateCredentials(Options(serviceUrl: null, accessKey: "chave", secretKey: "segredo"));

        var basic = Assert.IsType<BasicAWSCredentials>(credentials);
        Assert.Equal("chave", basic.GetCredentials().AccessKey);
    }

    [Fact]
    public void UsesTemporaryCredentialsWithSessionToken()
    {
        var options = Options(serviceUrl: null, accessKey: "chave", secretKey: "segredo");
        options.SessionToken = "token";

        options.Validate();

        var session = Assert.IsType<SessionAWSCredentials>(ObjectStorageS3DependencyInjectionExtensions.CreateCredentials(options));
        Assert.Equal("token", session.GetCredentials().Token);
    }

    [Fact]
    public void UsesTheRegionEndpointWithoutServiceUrl()
    {
        var config = ObjectStorageS3DependencyInjectionExtensions.CreateConfig(Options(serviceUrl: null, accessKey: null, secretKey: null));

        Assert.Equal(RegionEndpoint.SAEast1, config.RegionEndpoint);
        Assert.Null(config.ServiceURL);
        Assert.False(config.ForcePathStyle);
    }

    [Fact]
    public void UsesTheServiceUrlWhenInformed()
    {
        var config = ObjectStorageS3DependencyInjectionExtensions.CreateConfig(Options(serviceUrl: "http://objectstorage:8333", accessKey: "chave", secretKey: "segredo"));

        Assert.StartsWith("http://objectstorage:8333", config.ServiceURL, StringComparison.Ordinal);
        Assert.Equal("sa-east-1", config.AuthenticationRegion);
    }

    [Theory]
    [InlineData("nao-e-url", "chave", "segredo", null, "sa-east-1")]
    [InlineData(null, "chave", null, null, "sa-east-1")]
    [InlineData(null, null, "segredo", null, "sa-east-1")]
    [InlineData(null, null, null, "token", "sa-east-1")]
    [InlineData(null, null, null, null, "")]
    public void RejectsInconsistentOptions(string? serviceUrl, string? accessKey, string? secretKey, string? sessionToken, string region)
    {
        var options = Options(serviceUrl, accessKey, secretKey);
        options.SessionToken = sessionToken;
        options.Region = region;

        Assert.Throws<InvalidOperationException>(options.Validate);
    }
}
