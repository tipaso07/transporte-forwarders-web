using System.Security.Claims;
using System.Security.Cryptography;
using Amazon.S3;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.OrderRecords.Domain;
using TransporteForwarders.Api.Modules.OrderRecords.Infrastructure;
using static TransporteForwarders.Api.Modules.OrderRecords.Presentation.OrderRecordsAccess;

namespace TransporteForwarders.Api.Modules.OrderRecords.Presentation;

public static class OrderDocumentEndpoints
{
    private const int MaxFile = 4 * 1024 * 1024;
    public const int MaxUpload = MaxFile + 32 * 1024;
    private const int PageSize = 15;
    private static readonly byte[] PngHeader = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] JpegHeader = [255, 216, 255];
    public sealed record ReviewInput(Guid Id, int Version, string? Action);
    public sealed record LinkInput(Guid Id);

    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/documents", List);
        group.MapPost("/upload", Upload).RequireAuthorization("Operations").RequireRateLimiting("document-upload");
        group.MapPost("/documents-review", Review).RequireAuthorization("Operations").RequireRateLimiting("quote");
        group.MapPost("/download-link", Link).RequireRateLimiting("quote");
        group.MapGet("/local-file", DownloadLocal).RequireRateLimiting("quote");
    }

    private static IQueryable<OrderDocument> Visible(PortalDbContext db, ClaimsPrincipal actor, Guid orderId)
    {
        var orders = Orders(db, actor);
        var items = db.OrderDocuments.Where(d => d.OrderId == orderId && orders.Any(o => o.Id == d.OrderId));
        return Operations(actor) ? items : items.Where(d => d.State == "available" && d.Visibility == "client");
    }

    private static async Task<IResult> List(Guid orderId, int? page, ClaimsPrincipal actor, PortalDbContext db,
        DocumentStorage storage, CancellationToken ct)
    {
        if (!await Orders(db, actor).AnyAsync(o => o.Id == orderId, ct)) return Results.NotFound();
        var rows = await Visible(db, actor, orderId).AsNoTracking()
            .OrderByDescending(d => d.CreatedAt).ThenBy(d => d.Id)
            .Skip((Math.Clamp(page ?? 1, 1, 10000) - 1) * PageSize).Take(PageSize + 1)
            .Select(d => new { d.Id, d.FileName, d.Category, d.Visibility, d.State, d.SizeBytes, d.Version, d.CreatedAt })
            .ToListAsync(ct);
        return Results.Ok(new { items = rows.Take(PageSize), hasMore = rows.Count > PageSize, enabled = storage.Enabled });
    }

    private static async Task<IResult> Upload(Guid orderId, HttpRequest request, ClaimsPrincipal actor, PortalDbContext db,
        DocumentStorage storage, DocumentScanner scanner, CancellationToken ct)
    {
        if (!storage.Enabled) return StorageUnavailable();
        var order = await Orders(db, actor).AsNoTracking().Where(o => o.Id == orderId)
            .Select(o => new { o.CompanyId }).SingleOrDefaultAsync(ct);
        if (order is null) return Results.NotFound();
        if (request.ContentLength > MaxUpload) return TooLarge();
        if (!request.HasFormContentType || !(request.ContentType?.StartsWith("multipart/form-data;", StringComparison.OrdinalIgnoreCase) ?? false))
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

        var feature = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = MaxUpload;
        request.HttpContext.Features.Set<IFormFeature>(new FormFeature(request, new FormOptions
        {
            MultipartBodyLengthLimit = MaxUpload, ValueCountLimit = 8, ValueLengthLimit = 128,
            MultipartHeadersCountLimit = 8, MultipartHeadersLengthLimit = 4096
        }));

        IFormCollection form;
        try { form = await request.ReadFormAsync(ct); }
        catch (BadHttpRequestException ex) when (ex.StatusCode == 413) { return TooLarge(); }
        catch (InvalidDataException) { return InvalidFile(); }

        var file = form.Files.Count == 1 ? form.Files.GetFile("file") : null;
        var category = form["category"].ToString();
        var visibility = form["visibility"].ToString();
        if (file is null || file.Length < 5 || category is not ("guide" or "proof" or "photo" or "receipt") ||
            visibility is not ("client" or "internal")) return InvalidFile();
        if (file.Length > MaxFile) return TooLarge();
        var filename = file.FileName.Trim();
        if (filename.Length is < 3 or > 160 ||
            filename.Any(c => !(char.IsLetterOrDigit(c) || c is ' ' or '.' or '-' or '_' or '(' or ')')) ||
            filename.StartsWith('.') || filename.Contains("..", StringComparison.Ordinal)) return InvalidFile();

        await using var input = file.OpenReadStream();
        var bytes = new byte[(int)file.Length];
        await input.ReadExactlyAsync(bytes, ct);
        var contentType = GetContentType(filename, bytes);
        if (contentType is null || (category == "photo" && !contentType.StartsWith("image/", StringComparison.Ordinal)))
            return InvalidFile();
        var scan = await scanner.CheckAsync(bytes, storage.IsLocal, ct);
        if (scan == ScanResult.Unsafe)
            return Results.BadRequest(new { message = "El análisis de seguridad rechazó el archivo." });
        if (scan != ScanResult.Clean) return StorageUnavailable();

        var doc = new OrderDocument
        {
            OrderId = orderId, UploadedBy = Actor(actor), Category = category, Visibility = visibility,
            FileName = filename, ContentType = contentType, SizeBytes = bytes.Length,
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes))
        };
        db.OrderDocuments.Add(doc);
        await db.SaveChangesAsync(ct);
        try
        {
            await storage.PutAsync(doc, bytes, ct);
            doc.State = "quarantined";
        }
        catch (Exception ex) when (ex is AmazonS3Exception or IOException or UnauthorizedAccessException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            doc.State = "failed";
        }

        doc.Version++;
        Audit(db, doc, order.CompanyId, Actor(actor), doc.State == "failed" ? "upload_failed" : "uploaded");
        await db.SaveChangesAsync(ct);
        return doc.State == "failed" ? StorageUnavailable()
            : Results.Created($"/api/v1/order-records/{orderId}/documents", new { doc.Id, doc.State });
    }

    private static async Task<IResult> Review(Guid orderId, ReviewInput input, ClaimsPrincipal actor, PortalDbContext db,
        CancellationToken ct)
    {
        if (input.Action is not ("release" or "reject" or "archive") || input.Version < 1) return Results.BadRequest();
        var doc = await db.OrderDocuments.Include(d => d.Order)
            .SingleOrDefaultAsync(d => d.OrderId == orderId && d.Id == input.Id, ct);
        if (doc is null) return Results.NotFound();
        var expectedState = input.Action == "archive" ? "available" : "quarantined";
        if (doc.Version != input.Version || doc.State != expectedState)
            return Conflict("El documento ya cambió. Vuelve a consultarlo.");
        doc.State = input.Action switch { "release" => "available", "reject" => "rejected", _ => "archived" };
        doc.Version++;
        Audit(db, doc, doc.Order.CompanyId, Actor(actor), input.Action);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict("El documento ya cambió. Vuelve a consultarlo."); }
        return Results.NoContent();
    }

    private static async Task<IResult> Link(Guid orderId, LinkInput input, ClaimsPrincipal actor, PortalDbContext db,
        DocumentStorage storage, IDataProtectionProvider protection, CancellationToken ct)
    {
        var doc = await Downloadable(db, actor, orderId).AsNoTracking()
            .Include(d => d.Order).SingleOrDefaultAsync(d => d.Id == input.Id, ct);
        if (doc is null) return Results.NotFound();
        if (!storage.Enabled) return StorageUnavailable();

        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(3);
        var url = storage.IsLocal
            ? $"/api/order-records/local-file?orderId={orderId}&id={doc.Id}&token=" +
              Uri.EscapeDataString(Protector(protection).Protect(Grant(doc, actor), expiresAt))
            : storage.Presign(doc, expiresAt);
        Audit(db, doc, doc.Order.CompanyId, Actor(actor), "link_issued");
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { url, expiresAt });
    }

    private static async Task<IResult> DownloadLocal(Guid orderId, Guid id, string? token, ClaimsPrincipal actor,
        PortalDbContext db, DocumentStorage storage, IDataProtectionProvider protection, CancellationToken ct)
    {
        if (!storage.IsLocal || token is null or { Length: > 512 }) return Results.NotFound();
        var doc = await Downloadable(db, actor, orderId).AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, ct);
        if (doc is null) return Results.NotFound();
        try
        {
            if (!string.Equals(Protector(protection).Unprotect(token), Grant(doc, actor), StringComparison.Ordinal))
                return Results.NotFound();
            return Results.File(storage.OpenLocal(doc), doc.ContentType, fileDownloadName: doc.FileName);
        }
        catch (CryptographicException) { return Results.NotFound(); }
        catch (FileNotFoundException) { return Results.NotFound(); }
        catch (DirectoryNotFoundException) { return Results.NotFound(); }
    }

    private static IQueryable<OrderDocument> Downloadable(PortalDbContext db, ClaimsPrincipal actor, Guid orderId) =>
        Visible(db, actor, orderId).Where(d => d.State == "available" || (Operations(actor) && d.State == "quarantined"));

    private static ITimeLimitedDataProtector Protector(IDataProtectionProvider provider) =>
        provider.CreateProtector("tf.documents.local-download.v1").ToTimeLimitedDataProtector();

    private static string Grant(OrderDocument doc, ClaimsPrincipal actor) => $"{doc.OrderId:N}/{doc.Id:N}/{doc.Version}/{Actor(actor):N}";
    private static void Audit(PortalDbContext db, OrderDocument doc, Guid company, Guid actor, string action) =>
        db.AuditEvents.Add(new AuditEvent { CompanyId = company, ActorUserId = actor, ResourceId = doc.Id, Action = "orders.document." + action });

    private static string? GetContentType(string filename, ReadOnlySpan<byte> bytes) =>
        Path.GetExtension(filename).ToLowerInvariant() switch
        {
            ".pdf" when bytes.StartsWith("%PDF-"u8) && bytes.LastIndexOf("%%EOF"u8) >= Math.Max(5, bytes.Length - 1024) => "application/pdf",
            ".png" when bytes.Length >= 33 && bytes.StartsWith(PngHeader) && bytes.Slice(12, 4).SequenceEqual("IHDR"u8) => "image/png",
            ".jpg" or ".jpeg" when bytes.StartsWith(JpegHeader) && bytes[^2] == 255 && bytes[^1] == 217 => "image/jpeg",
            _ => null
        };

    private static IResult InvalidFile() => Results.BadRequest(new { message = "Adjunta un PDF, JPG o PNG válido y revisa el nombre y la categoría." });
    private static IResult TooLarge() => Results.Json(new { message = "El límite por documento es de 4 MB." }, statusCode: 413);
    private static IResult StorageUnavailable() => Results.Json(new { message = "El servicio de documentos no está disponible." }, statusCode: 503);
}
