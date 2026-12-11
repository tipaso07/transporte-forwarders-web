using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;

namespace TransporteForwarders.Api.Modules.Customers.Presentation;

public sealed record CompanyInput(string LegalName, string CountryCode, string TaxId);
public sealed record CompanySummary(Guid Id, string Name, string CountryCode, string TaxId, bool IsActive);

public static class CompanyEndpoints
{
    public static IEndpointRouteBuilder MapCompanyEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/companies").RequireAuthorization();
        group.MapGet("/", List);
        group.MapGet("/{id:guid}", Get);
        group.MapPost("/", Create).RequireAuthorization("Administrator");
        return routes;
    }
    private static Guid Actor(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static IQueryable<Company> Accessible(ClaimsPrincipal user, PortalDbContext db)
    {
        var query = db.Companies.AsNoTracking();
        if (user.IsInRole(PortalRoles.Administrator)) return query;
        var actor = Actor(user);
        return query.Where(c => c.IsActive && db.Memberships.Any(m =>
            m.CompanyId == c.Id && m.UserId == actor && m.IsActive));
    }
    private static async Task<IResult> List(ClaimsPrincipal user, PortalDbContext db, int? page, CancellationToken ct)
    {
        var offset = Math.Clamp(page ?? 1, 1, 10000) - 1;
        var companies = await Accessible(user, db).OrderBy(c => c.LegalName).ThenBy(c => c.Id)
            .Skip(offset * 50).Take(51)
            .Select(c => new CompanySummary(c.Id, c.LegalName, c.CountryCode, c.TaxId, c.IsActive)).ToListAsync(ct);
        return Results.Ok(new { items = companies.Take(50), hasMore = companies.Count > 50 });
    }
    private static async Task<IResult> Get(Guid id, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var company = await Accessible(user, db).Where(c => c.Id == id)
            .Select(c => new CompanySummary(c.Id, c.LegalName, c.CountryCode, c.TaxId, c.IsActive)).SingleOrDefaultAsync(ct);
        return company is null ? Results.NotFound() : Results.Ok(company);
    }
    private static async Task<IResult> Create(CompanyInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var name = input.LegalName?.Trim();
        var country = input.CountryCode?.Trim().ToUpperInvariant();
        var taxId = input.TaxId?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200 || country is null || country.Length != 2 ||
            !country.All(c => c is >= 'A' and <= 'Z') || string.IsNullOrWhiteSpace(taxId) || taxId.Length > 40)
            return Results.BadRequest(new { message = "Datos de empresa inválidos." });
        var company = new Company { LegalName = name, CountryCode = country, TaxId = taxId };
        db.Companies.Add(company);
        db.AuditEvents.Add(new AuditEvent { ActorUserId = Actor(user), CompanyId = company.Id, Action = "company.created", ResourceId = company.Id });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { return Results.Conflict(new { message = "La empresa ya está registrada." }); }
        return Results.Created($"/api/v1/companies/{company.Id}", new CompanySummary(company.Id, name, country, taxId, true));
    }
}