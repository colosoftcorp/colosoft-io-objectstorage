namespace Colosoft.IO.ObjectStorage.Test;

public class ObjectStorageBucketsTest
{
    [Theory]
    [InlineData("ecutter", "acme", "ecutter-acme")]
    [InlineData("ecutter", "Acme", "ecutter-acme")]
    [InlineData("ecutter-hml", "cliente-01", "ecutter-hml-cliente-01")]
    public void ForOrganizationUsesLowerCaseOrganization(string prefix, string organization, string expected) =>
        Assert.Equal(expected, ObjectStorageBuckets.ForOrganization(prefix, organization));

    [Theory]
    [InlineData("a_b")]
    [InlineData("-acme")]
    [InlineData("acme-")]
    [InlineData("organizacao-com-um-identificador-muito-longo-que-nao-cabe-no-nome")]
    public void ForOrganizationHashesNamesThatS3DoesNotAccept(string organization)
    {
        var bucket = ObjectStorageBuckets.ForOrganization("ecutter", organization);

        Assert.StartsWith("ecutter-", bucket, StringComparison.Ordinal);
        Assert.Equal("ecutter-".Length + ObjectStorageBuckets.HashLength, bucket.Length);
        Assert.Matches("^[a-z0-9-]+$", bucket);
        Assert.Equal(bucket, ObjectStorageBuckets.ForOrganization("ecutter", organization.ToUpperInvariant()));
    }

    [Fact]
    public void GlobalBucketIsReservedForTheServer()
    {
        Assert.Equal("ecutter-hml-global", ObjectStorageBuckets.Global("ecutter-hml"));
        Assert.NotEqual(ObjectStorageBuckets.Global("ecutter"), ObjectStorageBuckets.ForOrganization("ecutter", "global"));
        Assert.NotEqual(ObjectStorageBuckets.Global("ecutter"), ObjectStorageBuckets.ForOrganization("ecutter", "GLOBAL"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("Ecutter", false)]
    [InlineData("ecutter_hml", false)]
    [InlineData("-ecutter", false)]
    [InlineData("ecutter-", false)]
    [InlineData("ecutter", true)]
    [InlineData("ecutter-hml", true)]
    public void IsValidPrefixFollowsBucketRules(string? prefix, bool expected) =>
        Assert.Equal(expected, ObjectStorageBuckets.IsValidPrefix(prefix));

    [Theory]
    [InlineData("")]
    [InlineData("/absoluta")]
    [InlineData("pasta\\arquivo")]
    [InlineData("pasta/../fora")]
    [InlineData("./arquivo")]
    public void InvalidKeysAreRejected(string key) =>
        Assert.Throws<ArgumentException>(() => ObjectStorageKeys.Validate(key));

    [Fact]
    public void ValidateRequiresTheLocation()
    {
        var options = new ObjectStorageOptions
        {
            ServiceUrl = "http://localhost:8333",
            AccessKey = "key",
            SecretKey = "secret",
            BucketPrefix = "ecutter",
        };

        Assert.Throws<InvalidOperationException>(options.Validate);

        options.Environment = "local";
        options.Validate();
    }
}
