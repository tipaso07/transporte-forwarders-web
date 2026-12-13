using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Net.Http.Headers;
using TransporteForwarders.Api.Modules.OrderRecords.Domain;

namespace TransporteForwarders.Api.Modules.OrderRecords.Infrastructure;

internal sealed class DocumentStorage : IDisposable
{
    private readonly AmazonS3Client? s3;
    private readonly string? bucket;
    private readonly string? localRoot;
    public bool Enabled => s3 is not null || IsLocal;
    public bool IsLocal => localRoot is not null;

    public DocumentStorage(IConfiguration config, IWebHostEnvironment environment)
    {
        if (!config.GetValue<bool>("Documents:Enabled")) return;

        var account = config["Documents:R2AccountId"];
        var access = config["Documents:R2AccessKeyId"];
        var secret = config["Documents:R2SecretAccessKey"];
        bucket = config["Documents:R2Bucket"];
        if (account is { Length: 32 } && account.All(Uri.IsHexDigit) &&
            !string.IsNullOrWhiteSpace(access) && !string.IsNullOrWhiteSpace(secret) &&
            !string.IsNullOrWhiteSpace(bucket) && bucket.Length is >= 3 and <= 63 &&
            bucket.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'))
        {
            s3 = new AmazonS3Client(new BasicAWSCredentials(access, secret), new AmazonS3Config
            {
                ServiceURL = $"https://{account}.r2.cloudflarestorage.com",
                AuthenticationRegion = "auto",
                ForcePathStyle = true,
                MaxErrorRetry = 1,
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED
            });
        }
        else if (environment.IsDevelopment() && config["Documents:LocalRoot"] is { Length: > 0 } root)
        {
            var candidate = Path.GetFullPath(root);
            var relative = Path.GetRelativePath(environment.ContentRootPath, candidate);
            if (!Path.IsPathRooted(relative) && relative != ".." &&
                !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException("Set Documents:LocalRoot outside the app directory.");
            localRoot = candidate;
        }
    }

    public async Task PutAsync(OrderDocument doc, byte[] bytes, CancellationToken ct)
    {
        if (s3 is not null)
        {
            using var input = new MemoryStream(bytes, writable: false);
            var request = new PutObjectRequest
            {
                BucketName = bucket, Key = Key(doc), InputStream = input, UseChunkEncoding = false,
                ContentType = doc.ContentType, MD5Digest = Convert.ToBase64String(System.Security.Cryptography.MD5.HashData(bytes))
            };
            request.Headers.ContentDisposition = Attachment(doc.FileName);
            request.Headers.CacheControl = "private, no-store";
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            await s3.PutObjectAsync(request, timeout.Token);
            return;
        }

        var path = LocalPath(doc);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, bytes, ct);
            File.Move(temporary, path, overwrite: false);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public string Presign(OrderDocument doc, DateTimeOffset expires) => s3!.GetPreSignedURL(new GetPreSignedUrlRequest
    {
        BucketName = bucket, Key = Key(doc), Expires = expires.UtcDateTime, Verb = HttpVerb.GET
    });

    public Stream OpenLocal(OrderDocument doc) => File.OpenRead(LocalPath(doc));

    private static string Attachment(string filename)
    {
        var header = new ContentDispositionHeaderValue("attachment");
        header.SetHttpFileName(filename);
        return header.ToString();
    }

    private static string Key(OrderDocument doc) => $"orders/{doc.OrderId:N}/{doc.Id:N}";
    private string LocalPath(OrderDocument doc) => Path.Combine(localRoot!, "orders", doc.OrderId.ToString("N"), doc.Id.ToString("N"));
    public void Dispose() => s3?.Dispose();
}
