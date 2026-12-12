using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Fleet.Domain;
using TransporteForwarders.Api.Modules.Quotes.Domain;
using static TransporteForwarders.Api.Modules.Quotes.Presentation.QuoteEndpoints;

namespace TransporteForwarders.Api.Modules.Quotes.Presentation;

public sealed record SpotPublishInput(Guid SourceOrderId, string? Destination, DateOnly AvailableFrom,
    DateOnly AvailableUntil, DateOnly ExpiresOn, decimal MaxWeightKg, decimal MaxVolumeM3);
public sealed record SpotRequestInput(Guid OpportunityId, RequestInput? Details);
public sealed record SpotWithdrawInput(Guid Id);

public static class SpotQuoteEndpoints
{
    private static readonly string[] SourceStates =
        ["service_confirmed", "pickup_scheduled", "unit_assigned", "cargo_picked_up", "in_transit", "at_destination", "delivered"];
    private static Guid Actor(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static IResult Unavailable() => Results.Conflict(new { message = "La oportunidad Spot ya no está disponible." });

    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/spot-opportunities", List).RequireAuthorization("Operations");
        group.MapPost("/spot-publish", Publish).RequireAuthorization("Operations").RequireRateLimiting("quote");
        group.MapPost("/spot-withdraw", Withdraw).RequireAuthorization("Operations").RequireRateLimiting("quote");
        group.MapPost("/spot-search", Search).RequireRateLimiting("quote");
        group.MapPost("/spot", QuoteWorkflowEndpoints.CreateSpot).RequireRateLimiting("quote");
    }

    internal static IQueryable<SpotOpportunity> Matching(PortalDbContext db, string origin, string destination,
        DateOnly pickup, DateOnly delivery, decimal weight, decimal volume)
    {
        var today = Today;
        var start = StartOfDay(pickup).ToUniversalTime();
        var end = StartOfDay(delivery.AddDays(1)).ToUniversalTime();
        return db.SpotOpportunities.Where(o =>
            o.State == "published" && o.ExpiresOn >= today &&
            o.SourceOrder.Destination == origin && o.Destination == destination &&
            o.AvailableFrom <= pickup && o.AvailableUntil >= delivery &&
            o.SourceOrder.DeliveryDate < pickup && SourceStates.Contains(o.SourceOrder.State) &&
            (o.SourceOrder.State == "delivered" || o.SourceOrder.DeliveryDate >= today) &&
            o.MaxWeightKg >= weight && o.MaxVolumeM3 >= volume &&
            o.SourceOrder.Vehicle.IsActive && o.SourceOrder.Vehicle.State == "available" &&
            o.SourceOrder.Vehicle.Type.IsActive &&
            o.SourceOrder.Vehicle.Type.MaxWeightKg >= weight && o.SourceOrder.Vehicle.Type.MaxVolumeM3 >= volume &&
            !db.SpotOpportunities.Any(other => other.SourceOrderId == o.SourceOrderId && other.State == "used") &&
            !db.TransportOrders.Any(other => other.VehicleId == o.SourceOrder.VehicleId && other.Id != o.SourceOrderId &&
                other.State != "cancelled" &&
                ((other.DeliveryDate < today && other.State != "delivered") ||
                 (other.PickupDate <= pickup && other.DeliveryDate > o.SourceOrder.DeliveryDate))) &&
            !db.VehicleBlocks.Any(b => b.VehicleId == o.SourceOrder.VehicleId && b.IsActive &&
                b.StartsAt < end && b.EndsAt > start));
    }

    internal static IQueryable<SpotOpportunity> Matching(PortalDbContext db, QuoteRequest q) =>
        Matching(db, q.Origin, q.Destination, q.PickupDate, q.DeliveryDate, q.WeightKg, q.VolumeM3)
            .Where(o => o.Id == q.SpotOpportunityId);

    private static async Task<IResult> Search(EstimateInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var actor = Actor(user);
        if (!await db.Memberships.AnyAsync(m => m.UserId == actor && m.IsActive && m.Company.IsActive, ct))
            return Results.Forbid();

        var origin = Place(input.Origin);
        var destination = Place(input.Destination);
        if (!ValidPlace(origin) || !ValidPlace(destination) || origin == destination ||
            input.PickupDate < Today || input.DeliveryDate < input.PickupDate || input.DeliveryDate > Today.AddDays(90) ||
            !ValidCapacity(input.WeightKg, input.VolumeM3))
            return Results.BadRequest(new { message = "Revisa la ruta, fechas y capacidad solicitadas." });

        var items = await Matching(db, origin, destination, input.PickupDate, input.DeliveryDate, input.WeightKg, input.VolumeM3)
            .AsNoTracking().OrderBy(o => o.ExpiresOn).ThenBy(o => o.Id).Take(25)
            .Select(o => new
            {
                o.Id, Origin = o.SourceOrder.Destination, o.Destination, o.AvailableFrom, o.AvailableUntil, o.ExpiresOn,
                MaxWeightKg = Math.Min(o.MaxWeightKg, o.SourceOrder.Vehicle.Type.MaxWeightKg),
                MaxVolumeM3 = Math.Min(o.MaxVolumeM3, o.SourceOrder.Vehicle.Type.MaxVolumeM3)
            }).ToListAsync(ct);
        return Results.Ok(new { items });
    }

    private static async Task<IResult> List(PortalDbContext db, int? page, CancellationToken ct)
    {
        var skip = (Math.Clamp(page ?? 1, 1, 10000) - 1) * 50;
        var today = Today;
        var items = await db.SpotOpportunities.AsNoTracking().OrderByDescending(o => o.PublishedAt).ThenBy(o => o.Id)
            .Skip(skip).Take(51)
            .Select(o => new
            {
                o.Id, OrderNumber = o.SourceOrder.Number, Origin = o.SourceOrder.Destination, o.Destination,
                o.AvailableFrom, o.AvailableUntil, o.ExpiresOn, o.MaxWeightKg, o.MaxVolumeM3, o.PublishedAt,
                State = o.State == "published" && o.ExpiresOn < today ? "expired" : o.State
            }).ToListAsync(ct);
        return Results.Ok(new { items = items.Take(50), hasMore = items.Count > 50 });
    }

    private static async Task<IResult> Publish(SpotPublishInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var today = Today;
        var destination = Place(input.Destination);
        if (input.SourceOrderId == Guid.Empty || !ValidPlace(destination) || !ValidCapacity(input.MaxWeightKg, input.MaxVolumeM3) ||
            input.AvailableFrom < today || input.AvailableUntil < input.AvailableFrom || input.AvailableUntil > today.AddDays(90) ||
            input.ExpiresOn < today || input.ExpiresOn > input.AvailableUntil)
            return Results.BadRequest(new { message = "Revisa el viaje, destino, vigencia y capacidad." });

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockSource(db, input.SourceOrderId, ct);
        var source = await db.TransportOrders.AsNoTracking().Where(o => o.Id == input.SourceOrderId)
            .Select(o => new
            {
                o.Id, o.CompanyId, o.DeliveryDate, o.Destination, o.State, o.VehicleId
            }).SingleOrDefaultAsync(ct);
        if (source is null) return Results.NotFound();

        await LockVehicle(db, source.VehicleId, ct);
        var vehicle = await db.Vehicles.AsNoTracking().Include(v => v.Type).SingleAsync(v => v.Id == source.VehicleId, ct);
        if (!SourceStates.Contains(source.State) || (source.State != "delivered" && source.DeliveryDate < today) ||
            input.AvailableFrom <= source.DeliveryDate || destination == source.Destination ||
            !vehicle.IsActive || vehicle.State != "available" || !vehicle.Type.IsActive ||
            input.MaxWeightKg > vehicle.Type.MaxWeightKg || input.MaxVolumeM3 > vehicle.Type.MaxVolumeM3 ||
            await db.SpotOpportunities.AnyAsync(o => o.SourceOrderId == source.Id && (o.State == "used" ||
                (o.State == "published" && o.Destination == destination && o.ExpiresOn >= today &&
                 o.AvailableFrom <= input.AvailableUntil && o.AvailableUntil >= input.AvailableFrom)), ct))
            return Unavailable();

        var opportunity = new SpotOpportunity
        {
            SourceOrderId = source.Id, Destination = destination, PublishedBy = Actor(user),
            AvailableFrom = input.AvailableFrom, AvailableUntil = input.AvailableUntil, ExpiresOn = input.ExpiresOn,
            MaxWeightKg = input.MaxWeightKg, MaxVolumeM3 = input.MaxVolumeM3
        };
        db.SpotOpportunities.Add(opportunity);
        db.AuditEvents.Add(new AuditEvent
        {
            Action = "spot.published", ResourceId = opportunity.Id, CompanyId = source.CompanyId, ActorUserId = Actor(user)
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Results.Created("/api/v1/quotes/spot-opportunities", new { opportunity.Id });
    }

    private static async Task<IResult> Withdraw(SpotWithdrawInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var sourceId = await db.SpotOpportunities.AsNoTracking().Where(o => o.Id == input.Id)
            .Select(o => (Guid?)o.SourceOrderId).SingleOrDefaultAsync(ct);
        if (sourceId is not Guid id) return Results.NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockSource(db, id, ct);
        var opportunity = await db.SpotOpportunities.Include(o => o.SourceOrder).SingleAsync(o => o.Id == input.Id, ct);
        if (opportunity.State == "withdrawn") return Results.NoContent();
        if (opportunity.State != "published") return Unavailable();
        opportunity.State = "withdrawn";
        db.AuditEvents.Add(new AuditEvent
        {
            Action = "spot.withdrawn", ResourceId = opportunity.Id, CompanyId = opportunity.SourceOrder.CompanyId, ActorUserId = Actor(user)
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Results.NoContent();
    }

    // The caller holds the quote lock and owns the transaction that saves the reservation.
    internal static async Task<Vehicle?> ReserveCandidate(PortalDbContext db, QuoteRequest quote, Guid type, Guid actorId,
        CancellationToken ct)
    {
        var origin = await db.SpotOpportunities.AsNoTracking().Where(o => o.Id == quote.SpotOpportunityId)
            .Select(o => new { o.SourceOrderId, o.SourceOrder.VehicleId }).SingleOrDefaultAsync(ct);
        if (origin is null) return null;

        await LockSource(db, origin.SourceOrderId, ct);
        await LockVehicle(db, origin.VehicleId, ct);
        var eligible = await Matching(db, quote).AnyAsync(o =>
            o.SourceOrder.State == "delivered" && o.SourceOrder.Vehicle.TypeId == type, ct);
        if (!eligible) return null;

        var opportunities = await db.SpotOpportunities
            .Where(o => o.SourceOrderId == origin.SourceOrderId && o.State == "published").ToListAsync(ct);
        foreach (var item in opportunities)
            item.State = item.Id == quote.SpotOpportunityId ? "used" : "withdrawn";
        db.AuditEvents.Add(new AuditEvent
        {
            Action = "spot.used", ResourceId = quote.SpotOpportunityId, CompanyId = quote.CompanyId, ActorUserId = actorId
        });
        return await db.Vehicles.Include(v => v.Type).SingleAsync(v => v.Id == origin.VehicleId, ct);
    }

    private static Task<int> LockSource(PortalDbContext db, Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.transport_orders WHERE "Id" = {id} FOR UPDATE""", ct);

    private static Task<int> LockVehicle(PortalDbContext db, Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.vehicles WHERE "Id" = {id} FOR UPDATE""", ct);

    private static bool ValidCapacity(decimal weight, decimal volume) =>
        weight > 0 && weight <= 100000 && decimal.Round(weight, 2) == weight &&
        volume > 0 && volume <= 1000 && decimal.Round(volume, 3) == volume;
}
