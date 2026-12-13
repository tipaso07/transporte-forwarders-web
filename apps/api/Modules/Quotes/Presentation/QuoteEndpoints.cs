using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Quotes.Domain;

namespace TransporteForwarders.Api.Modules.Quotes.Presentation;

public sealed record TariffInput(string Origin, string Destination, Guid VehicleTypeId, decimal Amount, string Currency, DateOnly ValidFrom, DateOnly ValidUntil, string? Conditions);
public sealed record EstimateInput(string Origin, string Destination, DateOnly PickupDate, DateOnly DeliveryDate, decimal WeightKg, decimal VolumeM3, bool RequiresManualReview = false);
public sealed record TariffStatusInput(Guid Id);

public static class QuoteEndpoints
{
    public static IEndpointRouteBuilder MapQuoteEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/quotes").RequireAuthorization().WithTags("Quotes");
        group.MapGet("/tariffs", ListTariffs).RequireAuthorization("Operations");
        group.MapPost("/tariffs", CreateTariff).RequireAuthorization("Operations");
        group.MapPost("/tariffs-retire", RetireTariff).RequireAuthorization("Operations");
        group.MapGet("/routes", Routes);
        group.MapPost("/estimate", Estimate).RequireRateLimiting("quote");
        QuoteWorkflowEndpoints.Map(group);
        SpotQuoteEndpoints.Map(group);
        return routes;
    }

    private static Guid Actor(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    internal static string Place(string? input) => string.Join(" ", (input ?? "").Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    internal static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5));
    internal static DateTimeOffset StartOfDay(DateOnly date) => new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-5));
    internal static bool ValidPlace(string value) => value.Length is >= 2 and <= 100 && !value.Any(char.IsControl);
    private static Task<bool> CanEstimate(ClaimsPrincipal user, PortalDbContext db, CancellationToken ct) =>
        user.IsInRole("Operations") ? Task.FromResult(true) : db.Memberships.AnyAsync(m => m.UserId == Actor(user) && m.IsActive && m.Company.IsActive, ct);

    private static async Task<IResult> ListTariffs(PortalDbContext db, int? page, CancellationToken ct)
    {
        var offset = Math.Clamp(page ?? 1, 1, 10000) - 1;
        var items = await db.RouteTariffs.AsNoTracking().OrderByDescending(t => t.CreatedAt).ThenBy(t => t.Id)
            .Skip(offset * 50).Take(51).Select(t => new { t.Id, t.Origin, t.Destination, Model = t.VehicleType.Name, t.Amount, t.Currency, t.ValidFrom, t.ValidUntil, t.Conditions, t.IsActive }).ToListAsync(ct);
        return Results.Ok(new { items = items.Take(50), hasMore = items.Count > 50 });
    }

    private static async Task<IResult> CreateTariff(TariffInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var origin = Place(input.Origin);
        var destination = Place(input.Destination);
        var currency = (input.Currency ?? "").Trim().ToUpperInvariant();
        var conditions = (input.Conditions ?? "").Trim();
        if (!ValidPlace(origin) || !ValidPlace(destination) || origin == destination ||
            input.Amount is <= 0 or > 100000000 || decimal.Round(input.Amount, 2) != input.Amount ||
            currency is not ("PEN" or "USD") || input.ValidFrom < Today || input.ValidUntil < input.ValidFrom ||
            input.ValidUntil > Today.AddYears(2) || conditions.Length is < 1 or > 500 ||
            !await db.VehicleTypes.AnyAsync(t => t.Id == input.VehicleTypeId && t.IsActive, ct))
            return Results.BadRequest(new { message = "Revisa ruta, importe, moneda, vigencia, condiciones y modelo." });
        var tariff = new RouteTariff { Origin = origin, Destination = destination, VehicleTypeId = input.VehicleTypeId, Amount = input.Amount, Currency = currency, ValidFrom = input.ValidFrom, ValidUntil = input.ValidUntil, Conditions = conditions };
        db.RouteTariffs.Add(tariff);
        db.AuditEvents.Add(new AuditEvent { ActorUserId = Actor(user), ResourceId = tariff.Id, Action = "quotes.tariff.created" });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { return Results.Conflict(new { message = "Ya existe una tarifa vigente registrada para esta ruta, modelo y moneda. Retírala antes de registrar su reemplazo." }); }
        return Results.Created($"/api/v1/quotes/tariffs/{tariff.Id}", new { tariff.Id });
    }

    private static async Task<IResult> RetireTariff(TariffStatusInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.route_tariffs WHERE "Id" = {input.Id} FOR UPDATE""", ct);
        var tariff = await db.RouteTariffs.FindAsync([input.Id], ct);
        if (tariff is null) return Results.NotFound();
        if (!tariff.IsActive) return Results.NoContent();
        tariff.IsActive = false;
        db.AuditEvents.Add(new AuditEvent { ActorUserId = Actor(user), ResourceId = tariff.Id, Action = "quotes.tariff.retired" });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Routes(ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (!await CanEstimate(user, db, ct)) return Results.Forbid();
        var today = Today;
        var routes = await db.RouteTariffs.AsNoTracking().Where(t => t.IsActive && t.ValidUntil >= today && t.VehicleType.IsActive)
            .Select(t => new { t.Origin, t.Destination }).Distinct().OrderBy(t => t.Origin).ThenBy(t => t.Destination).Take(500).ToListAsync(ct);
        return Results.Ok(routes);
    }

    private static async Task<IResult> Estimate(EstimateInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (!await CanEstimate(user, db, ct)) return Results.Forbid();
        var origin = Place(input.Origin);
        var destination = Place(input.Destination);
        var today = Today;
        if (!ValidPlace(origin) || !ValidPlace(destination) || origin == destination ||
            input.PickupDate < today || input.DeliveryDate < input.PickupDate || input.DeliveryDate > today.AddDays(90) ||
            input.WeightKg <= 0 || input.WeightKg > 100000 || input.VolumeM3 <= 0 || input.VolumeM3 > 1000 ||
            decimal.Round(input.WeightKg, 2) != input.WeightKg || decimal.Round(input.VolumeM3, 3) != input.VolumeM3)
            return Results.BadRequest(new { message = "Revisa la ruta, fechas, peso y volumen de la carga." });
        if (input.RequiresManualReview)
            return Results.Ok(new { items = Array.Empty<object>(), status = "review_required", requiresConfirmation = true });
        var start = StartOfDay(input.PickupDate).ToUniversalTime();
        var end = StartOfDay(input.DeliveryDate.AddDays(1)).ToUniversalTime();
        var items = await db.RouteTariffs.AsNoTracking()
            .Where(t => t.IsActive && t.Origin == origin && t.Destination == destination && t.ValidFrom <= input.PickupDate && t.ValidUntil >= input.DeliveryDate &&
                t.VehicleType.IsActive && t.VehicleType.MaxWeightKg >= input.WeightKg && t.VehicleType.MaxVolumeM3 >= input.VolumeM3 &&
                db.Vehicles.Any(v => v.TypeId == t.VehicleTypeId && v.IsActive && v.State == "available" &&
                    !db.TransportOrders.Any(o => o.VehicleId == v.Id && o.DeliveryDate < today && o.State != "delivered" && o.State != "cancelled") &&
                    !db.VehicleBlocks.Any(b => b.VehicleId == v.Id && b.IsActive && b.StartsAt < end && b.EndsAt > start)))
            .OrderBy(t => t.Currency).ThenBy(t => t.Amount).ThenBy(t => t.Id).Take(100)
            .Select(t => new { TariffId = t.Id, Model = t.VehicleType.Name, t.VehicleType.MaxWeightKg, t.VehicleType.MaxVolumeM3, t.Amount, t.Currency, t.ValidUntil, t.Conditions })
            .ToListAsync(ct);
        return Results.Ok(new { items, status = items.Count == 0 ? "review_required" : "indicative", requiresConfirmation = true });
    }
}
