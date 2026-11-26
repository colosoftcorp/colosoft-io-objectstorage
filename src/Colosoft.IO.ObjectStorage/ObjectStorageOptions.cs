using System;

namespace Colosoft.IO.ObjectStorage;

public class ObjectStorageOptions
{
    public const string SectionName = "ObjectStorage";

    public bool Enabled { get; set; }

    public string? ServiceUrl { get; set; }

    public string? AccessKey { get; set; }

    public string? SecretKey { get; set; }

    public string? SessionToken { get; set; }

    public bool ForcePathStyle { get; set; } = true;

    public string Region { get; set; } = "us-east-1";

    public string? BucketPrefix { get; set; }

    public string? Environment { get; set; }

    public int TimeoutSeconds { get; set; } = 60;

    public int MultipartThresholdMegabytes { get; set; } = 64;

    public int MultipartPartSizeMegabytes { get; set; } = 16;

    public bool HasStaticCredentials => !string.IsNullOrWhiteSpace(this.AccessKey) && !string.IsNullOrWhiteSpace(this.SecretKey);

    public void Validate()
    {
        if (!string.IsNullOrWhiteSpace(this.ServiceUrl) && !Uri.TryCreate(this.ServiceUrl, UriKind.Absolute, out _))
        {
            throw new InvalidOperationException($"{SectionName}:{nameof(this.ServiceUrl)} precisa ser uma URL absoluta.");
        }

        if (string.IsNullOrWhiteSpace(this.Region))
        {
            throw new InvalidOperationException($"{SectionName}:{nameof(this.Region)} é obrigatório.");
        }

        if (string.IsNullOrWhiteSpace(this.AccessKey) != string.IsNullOrWhiteSpace(this.SecretKey))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(this.AccessKey)} e {SectionName}:{nameof(this.SecretKey)} são informados juntos; sem os dois, as credenciais vêm da cadeia padrão do SDK.");
        }

        if (!string.IsNullOrWhiteSpace(this.SessionToken) && !this.HasStaticCredentials)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(this.SessionToken)} exige {SectionName}:{nameof(this.AccessKey)} e {SectionName}:{nameof(this.SecretKey)}.");
        }

        this.ValidateLocation();

        if (this.TimeoutSeconds <= 0)
        {
            throw new InvalidOperationException($"{SectionName}:{nameof(this.TimeoutSeconds)} precisa ser maior que zero.");
        }

        if (this.MultipartPartSizeMegabytes < 5 || this.MultipartPartSizeMegabytes > 5120)
        {
            throw new InvalidOperationException($"{SectionName}:{nameof(this.MultipartPartSizeMegabytes)} precisa ficar entre 5 e 5120 (limites de parte do S3).");
        }

        if (this.MultipartThresholdMegabytes <= 0)
        {
            throw new InvalidOperationException($"{SectionName}:{nameof(this.MultipartThresholdMegabytes)} precisa ser maior que zero.");
        }
    }

    public void ValidateLocation()
    {
        if (!ObjectStorageBuckets.IsValidPrefix(this.BucketPrefix))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(this.BucketPrefix)} é obrigatório e aceita só letras minúsculas, números e hífen, com até {ObjectStorageBuckets.PrefixMaxLength} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(this.Environment))
        {
            throw new InvalidOperationException($"{SectionName}:{nameof(this.Environment)} é obrigatório.");
        }
    }
}
