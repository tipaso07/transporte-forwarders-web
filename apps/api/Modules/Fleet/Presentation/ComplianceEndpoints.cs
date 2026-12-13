using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Fleet.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;

namespace TransporteForwarders.Api.Modules.Fleet.Presentation;

internal static class ComplianceEndpoints
{
    private const string Soat = "soat";
    private const string Inspection = "inspection";
    private const string License = "license";
    private const int PageSize = 30;

    internal sealed record DocumentInput(Guid SubjectId, string? Kind, Guid? CurrentId,
        string? DocumentNumber, string? LicenseCategory, DateOnly? ExpiresOn);
    private sealed class Row
    {
        public Guid SubjectId { get; init; }
        public required string Label { get; init; }
        public Guid? CurrentId { get; init; }
        public DateOnly? ExpiresOn { get; init; }
    }

    internal static void MapComplianceEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/compliance").RequireAuthorization("ManageDrivers");
        group.MapGet("/records", List);
        group.MapGet("/alerts", Alerts);
        group.MapGet("/history", History);
        group.MapPost("/records", Record).RequireRateLimiting("quote");
    }

    private static bool ValidKind(string? kind) => kind is Soat or Inspection or License;

    private static DateOnly Today() => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5)).DateTime);

    private static IQueryable<ComplianceDocument> Documents(PortalDbContext db, string kind, Guid subjectId) =>
        db.ComplianceDocuments.Where(item => item.Kind == kind &&
            (kind == License ? item.DriverId == subjectId : item.VehicleId == subjectId));

    private static IQueryable<Row> Rows(PortalDbContext db, string kind)
    {
        var current = db.ComplianceDocuments.AsNoTracking().Where(item => item.IsCurrent && item.Kind == kind);
        if (kind == License)
            return from driver in db.Drivers.AsNoTracking()
                   where driver.IsActive && driver.User.IsActive
                   join document in current on driver.UserId equals document.DriverId into documents
                   from document in documents.DefaultIfEmpty()
                   select new Row { SubjectId = driver.UserId, Label = driver.User.FullName, CurrentId = (Guid?)document.Id, ExpiresOn = (DateOnly?)document.ExpiresOn };

        return from vehicle in db.Vehicles.AsNoTracking()
               where vehicle.IsActive
               join document in current on vehicle.Id equals document.VehicleId into documents
               from document in documents.DefaultIfEmpty()
               select new Row { SubjectId = vehicle.Id, Label = vehicle.Plate, CurrentId = (Guid?)document.Id, ExpiresOn = (DateOnly?)document.ExpiresOn };
    }

    private static async Task<IResult> List(string? kind, string? status, int? page, PortalDbContext db, CancellationToken ct)
    {
        if (!ValidKind(kind) || status is not (null or "all" or "upcoming" or "expired" or "current" or "missing"))
            return Results.BadRequest();

        var today = Today();
        var limit = today.AddDays(30);
        var query = Rows(db, kind!);
        query = status switch
        {
            "upcoming" => query.Where(item => item.ExpiresOn >= today && item.ExpiresOn <= limit),
            "expired" => query.Where(item => item.ExpiresOn < today),
            "current" => query.Where(item => item.ExpiresOn > limit),
            "missing" => query.Where(item => item.ExpiresOn == null),
            _ => query
        };
        var offset = (Math.Clamp(page ?? 1, 1, 10000) - 1) * PageSize;
        var data = await query.OrderBy(item => item.ExpiresOn == null).ThenBy(item => item.ExpiresOn)
            .ThenBy(item => item.Label).ThenBy(item => item.SubjectId)
            .Skip(offset).Take(PageSize + 1).ToListAsync(ct);
        return Results.Ok(new { today, items = data.Take(PageSize), hasMore = data.Count > PageSize });
    }

    private static async Task<IResult> Alerts(PortalDbContext db, CancellationToken ct)
    {
        var today = Today();
        var day7 = today.AddDays(7);
        var day15 = today.AddDays(15);
        var day30 = today.AddDays(30);
        var dates = Rows(db, Soat).Select(row => row.ExpiresOn)
            .Concat(Rows(db, Inspection).Select(row => row.ExpiresOn))
            .Concat(Rows(db, License).Select(row => row.ExpiresOn));
        var counts = await dates.Where(date => date <= day30)
            .GroupBy(date => date < today ? "expired" : date <= day7 ? "within7" : date <= day15 ? "within15" : "within30")
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Status, item => item.Count, ct);
        return Results.Ok(new {
            expired = counts.GetValueOrDefault("expired"),
            within7 = counts.GetValueOrDefault("within7"),
            within15 = counts.GetValueOrDefault("within15"),
            within30 = counts.GetValueOrDefault("within30")
        });
    }

    private static async Task<IResult> History(string? kind, Guid subjectId, int? page, PortalDbContext db, CancellationToken ct)
    {
        if (!ValidKind(kind)) return Results.BadRequest();
        var subject = await Rows(db, kind!).SingleOrDefaultAsync(row => row.SubjectId == subjectId, ct);
        if (subject is null) return Results.NotFound();
        var offset = (Math.Clamp(page ?? 1, 1, 10000) - 1) * PageSize;
        var items = await Documents(db, kind!, subjectId).AsNoTracking()
            .OrderByDescending(item => item.RecordedAt).ThenBy(item => item.Id)
            .Skip(offset).Take(PageSize + 1)
            .Select(item => new { item.DocumentNumber, item.LicenseCategory, item.ExpiresOn, item.RecordedAt, item.IsCurrent })
            .ToListAsync(ct);
        return Results.Ok(new { subject, items = items.Take(PageSize), hasMore = items.Count > PageSize });
    }

    private static async Task<IResult> Record(DocumentInput input, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        if (!ValidKind(input.Kind)) return Results.BadRequest();
        var kind = input.Kind!;
        var license = kind == License;
        if (!license && !actor.IsInRole(PortalRoles.Operations)) return Results.Forbid();

        var number = input.DocumentNumber?.Trim();
        var category = license ? input.LicenseCategory?.Trim().ToUpperInvariant() : null;
        if (number is not { Length: >= 1 and <= 60 } || number.Any(char.IsControl) ||
            input.ExpiresOn is not DateOnly expiry || expiry.Year < 1900 || expiry > Today().AddYears(20) ||
            (license && (category is not { Length: >= 1 and <= 20 } || category.Any(char.IsControl))))
            return Results.BadRequest(new { message = "Revisa el número, la fecha de vencimiento y, para licencias, la categoría." });

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (license)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM tf.driver_accounts WHERE \"UserId\" = {input.SubjectId} FOR UPDATE", ct);
        else
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM tf.vehicles WHERE \"Id\" = {input.SubjectId} FOR UPDATE", ct);

        var subject = await Rows(db, kind).SingleOrDefaultAsync(row => row.SubjectId == input.SubjectId, ct);
        if (subject is null) return Results.NotFound();
        if (subject.CurrentId != input.CurrentId)
            return Results.Conflict(new { message = "El registro cambió. Actualiza la página antes de guardar." });

        var active = Documents(db, kind, input.SubjectId).Where(item => item.IsCurrent);
        var existing = await active.AsNoTracking().SingleOrDefaultAsync(ct);
        if (existing is not null && existing.DocumentNumber == number && existing.LicenseCategory == category && existing.ExpiresOn == expiry)
            return Results.NoContent();
        if (existing is not null)
            await active.ExecuteUpdateAsync(update => update.SetProperty(item => item.IsCurrent, false), ct);

        var userId = Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var record = new ComplianceDocument {
            VehicleId = license ? null : input.SubjectId, DriverId = license ? input.SubjectId : null,
            Kind = kind, DocumentNumber = number, LicenseCategory = category, ExpiresOn = expiry, RecordedBy = userId
        };
        db.ComplianceDocuments.Add(record);
        db.AuditEvents.Add(new AuditEvent { ActorUserId = userId, ResourceId = record.Id, Action = "compliance." + kind + ".recorded" });
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { message = "El registro cambió. Actualiza la página antes de guardar." });
        }
        return Results.NoContent();
    }
}
