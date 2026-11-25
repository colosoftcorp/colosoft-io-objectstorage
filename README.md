# Colosoft IO Object Storage

Armazenamento de arquivos em object storage para os produtos da Colosoft, com um bucket por
organização e por ambiente.

| Pacote | Conteúdo |
| --- | --- |
| `Colosoft.IO.ObjectStorage` | Contratos (`IObjectStorage`, `IGlobalObjectStorage`, `IObjectStorageTenant`), opções, regras de bucket e de chave, marca de ambiente e a implementação em memória (`AddObjectStorageMemoryServices`) |
| `Colosoft.IO.ObjectStorage.S3` | Implementação S3 sobre o `AWSSDK.S3` (AWS S3, SeaweedFS, MinIO e compatíveis): `AddObjectStorageS3Services` |
| `Colosoft.IO.ObjectStorage.FileSystem` | Implementação em disco, para instalações sem servidor S3: `AddObjectStorageFileSystemServices` |

Os pacotes têm alvo `netstandard2.0` e `net8.0`.

## Conceitos

- **Bucket por organização**: `{BucketPrefix}-{organização em minúsculas}`. Quando a organização não
  cabe nas regras de nome do S3 (ou é `global`), o sufixo vira os 20 primeiros caracteres do SHA-256.
  A organização vem do `IObjectStorageTenant`, que cada aplicação implementa.
- **Bucket global** (`IGlobalObjectStorage`): `{BucketPrefix}-global`, para o que é do servidor e não
  de uma organização.
- **Marca de ambiente**: na primeira gravação, o bucket recebe o objeto `.environment` com o valor de
  `ObjectStorageOptions.Environment`. Gravar num bucket marcado com outro ambiente falha, e
  `BelongsToEnvironment` permite que rotinas de limpeza confiram o bucket antes de apagar. Assim dois
  ambientes podem dividir o mesmo servidor, cada um com o seu `BucketPrefix`.
- **Chaves**: relativas ao bucket, separadas por `/`, sem `..`, `.` nem barra inicial.

## Uso

```csharp
services
    .AddObjectStorageS3Services(new ObjectStorageOptions
    {
        ServiceUrl = "http://objectstorage:8333",
        AccessKey = "...",
        SecretKey = "...",
        BucketPrefix = "ecutter",
        Environment = "producao",
    })
    .AddScoped<IObjectStorageTenant, MinhaOrganizacaoAtual>();
```

`IObjectStorage` é scoped (bucket da organização atual); `IGlobalObjectStorage` é singleton.

### Endpoint e credenciais

| Configuração | Comportamento |
|---|---|
| `ServiceUrl` informado | Usa a URL (SeaweedFS, MinIO, R2 e outros compatíveis); `Region` vira a região de assinatura |
| `ServiceUrl` vazio | Usa o endpoint da AWS da `Region` (por exemplo `sa-east-1`); prefira `ForcePathStyle = false` |
| `AccessKey` + `SecretKey` | Chave fixa |
| `AccessKey` + `SecretKey` + `SessionToken` | Credencial temporária do STS |
| Sem `AccessKey` e `SecretKey` | Cadeia padrão do SDK: variáveis `AWS_*`, perfil, SSO, *web identity* e role da EC2/ECS/EKS |

`AccessKey` e `SecretKey` vão juntos, e `SessionToken` exige os dois. Na AWS, o nome do bucket é único
no mundo todo: use um `BucketPrefix` bem distintivo.

```csharp
services.AddObjectStorageS3Services(new ObjectStorageOptions
{
    Region = "sa-east-1",
    ForcePathStyle = false,
    BucketPrefix = "minhaempresa-ecutter",
    Environment = "producao",
});
```

## Testes

`dotnet test` roda os testes de contrato em memória e em disco. Para rodar também contra um S3 real,
defina `COLOSOFT_TEST_S3_URL` (e, se preciso, `COLOSOFT_TEST_S3_ACCESS_KEY` e
`COLOSOFT_TEST_S3_SECRET_KEY`). O CI sobe um SeaweedFS com as credenciais de
`.github/seaweedfs/s3.json`.

## Publicação

A versão vem da tag (`MinVer`). O workflow `release.yml` publica no feed privado da Colosoft
(`https://www.colosoft.com.br/nuget`) com o secret `COLOSOFT_NUGET_API_KEY`.
