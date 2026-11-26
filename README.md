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

### Leitura e gravação em stream

Nada é carregado inteiro em memória pela biblioteca:

| Operação | Comportamento |
| --- | --- |
| `Put(key, stream, contentType, ct)` | Aceita stream com ou sem tamanho conhecido. Na S3, até `MultipartThresholdMegabytes` (64) vai num envio só; acima disso, ou sem tamanho, vai em partes de `MultipartPartSizeMegabytes` (16, mínimo 5) e a memória usada fica em uma parte. Falha ou cancelamento abortam o upload e o objeto não fica visível |
| `OpenRead(key, ct)` | Devolve `ObjectStorageContent` (`Stream`, `Length`, `TotalLength`, `ContentType`, `LastModified`) ou `null` se o objeto não existe. **Quem abre descarta** (`await using`): na S3 o conteúdo segura a conexão HTTP até o descarte |
| `OpenRead(key, offset, length, ct)` | Só a faixa pedida (`length` nulo = até o fim). Faixa além do fim devolve conteúdo vazio |
| `Stat(key, ct)` | Tamanho, data e tipo, sem baixar o conteúdo |
| `CopyTo(key, destination, ct)` | Copia direto para outro stream (arquivo, resposta HTTP) |
| `ObjectStorageContent.ToArray(ct)` | Para objetos pequenos (fotos, JSON): lê exatamente `Length` bytes, sem buffers intermediários |

`HashingStream` calcula o hash (por exemplo SHA-256) do que passa por ele, na leitura ou na gravação,
para conferir a integridade sem ler o conteúdo de novo:

```csharp
await using var content = await storage.OpenRead(key, ct);
using var hashing = new HashingStream(content!.Stream, HashAlgorithmName.SHA256, leaveOpen: true);
await hashing.CopyToAsync(destino, ct);
var sha256 = hashing.GetHashHex();
```

O `TimeoutSeconds` vale por requisição. Num envio em partes, cada parte é uma requisição; num envio
único, o arquivo inteiro precisa caber no tempo (até 64 MB por padrão).

Uploads em partes interrompidos por queda do processo (sem chance de abortar) deixam partes órfãs no
servidor; configure no storage uma regra de limpeza de uploads incompletos, se ele oferecer.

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
