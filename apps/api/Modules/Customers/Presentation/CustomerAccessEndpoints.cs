using System.Net.Mail;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Presentation;

namespace TransporteForwarders.Api.Modules.Customers.Presentation;

internal static class CustomerAccessEndpoints
{
    internal sealed record Application(string? LegalName, string? CountryCode, string? TaxId,
        string? ContactName, string? Email, string? Phone, string? TurnstileToken);
    internal sealed record Decision(Guid Id, bool? Approve);

    internal static void MapCustomerAccessEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/auth");
        group.MapPost("/request-customer-access", Submit).AllowAnonymous().RequireRateLimiting("customer-access");
        group.MapGet("/customer-access-requests", List).RequireAuthorization("Administrator");
        group.MapPost("/review-customer-access", Review).RequireAuthorization("Administrator");
    }

    private static async Task<IResult> Submit(Application input, PortalDbContext db,
        IConfiguration configuration, IWebHostEnvironment environment, TurnstileVerifier turnstile, CancellationToken ct)
    {
        if (!environment.IsDevelopment() && !configuration.GetValue<bool>("Portal:EnableCustomerAccessRequests"))
            return Results.NotFound();

        var legalName = input.LegalName?.Trim();
        var country = input.CountryCode?.Trim().ToUpperInvariant();
        var taxId = input.TaxId?.Trim().ToUpperInvariant();
        var contact = input.ContactName?.Trim();
        var email = input.Email?.Trim();
        var phone = input.Phone?.Trim();
        if (legalName is not { Length: >= 2 and <= 200 } || contact is not { Length: >= 2 and <= 160 } ||
            country is not ("PE" or "BO") || taxId is not { Length: >= 5 and <= 40 } ||
            !taxId.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ||
            (country == "PE" && (taxId.Length != 11 || !taxId.All(char.IsAsciiDigit))) ||
            email is not { Length: <= 254 } || !MailAddress.TryCreate(email, out var address) || address.Address != email ||
            email.Any(char.IsWhiteSpace) ||
            phone is not { Length: >= 7 and <= 32 } || phone.Count(char.IsAsciiDigit) < 7 ||
            !phone.All(c => char.IsAsciiDigit(c) || c is '+' or '-' or '(' or ')' or ' ') ||
            legalName.Any(char.IsControl) || contact.Any(char.IsControl))
            return Results.BadRequest(new { message = "Revisa los datos de la empresa y de contacto." });

        if (!await turnstile.VerifyCustomerAccessAsync(input.TurnstileToken, ct))
            return Results.BadRequest(new { message = "Completa la verificación y vuelve a intentar." });

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO tf.customer_access_requests ("Id", "LegalName", "CountryCode", "TaxId", "ContactName", "Email", "Phone", "CreatedAt")
            VALUES ({Guid.NewGuid()}, {legalName}, {country}, {taxId}, {contact}, {email.ToLowerInvariant()}, {phone}, {DateTimeOffset.UtcNow})
            ON CONFLICT ("CountryCode", "TaxId", "Email") WHERE "ReviewedAt" IS NULL DO NOTHING
            """, ct);

        return Results.Accepted();
    }

    private static async Task<IResult> List(PortalDbContext db, CancellationToken ct)
    {
        var items = await db.CustomerAccessRequests.AsNoTracking()
            .Where(request => request.ReviewedAt == null)
            .OrderBy(request => request.CreatedAt).ThenBy(request => request.Id).Take(51)
            .Select(request => new { request.Id, request.LegalName, request.CountryCode, request.TaxId,
                request.ContactName, request.Email, request.Phone, request.CreatedAt })
            .ToListAsync(ct);
        return Results.Ok(new { items = items.Take(50), hasMore = items.Count > 50 });
    }

    private static async Task<IResult> Review(Decision input, ClaimsPrincipal principal, PortalDbContext db, CancellationToken ct)
    {
        if (input.Approve is not bool approve) return Results.BadRequest();
        var request = await db.CustomerAccessRequests.SingleOrDefaultAsync(item => item.Id == input.Id, ct);
        if (request is null) return Results.NotFound();
        if (request.ReviewedAt is not null) return Results.Conflict();

        var actor = Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (approve)
        {
            var company = await db.Companies.SingleOrDefaultAsync(
                item => item.CountryCode == request.CountryCode && item.TaxId == request.TaxId, ct);
            if (company is { IsActive: false })
                return Results.Conflict(new { message = "La empresa está inactiva. Revisa su registro antes de aprobar." });
            if (company is null)
            {
                company = new Company { LegalName = request.LegalName, CountryCode = request.CountryCode, TaxId = request.TaxId };
                db.Companies.Add(company);
                db.AuditEvents.Add(new AuditEvent { ActorUserId = actor, CompanyId = company.Id, ResourceId = company.Id, Action = "company.created" });
            }
            request.CompanyId = company.Id;
        }

        request.ReviewedAt = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(new AuditEvent { ActorUserId = actor, CompanyId = request.CompanyId, ResourceId = request.Id,
            Action = approve ? "customer_access.approved" : "customer_access.rejected" });

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Results.Conflict(); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Results.Conflict(); }

        return Results.Ok(new { request.CompanyId });
    }
}
