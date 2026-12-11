using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Fleet.Domain;

namespace TransporteForwarders.Api.Modules.Fleet.Presentation;

public sealed record VehicleTypeInput(string Name, decimal MaxWeightKg, decimal MaxVolumeM3);
public sealed record VehicleInput(Guid TypeId, string Plate);
public sealed record VehicleStatusInput(Guid Id, bool? IsActive);
public sealed record VehicleBlockInput(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Kind);

public static class FleetEndpoints
{
    public static IEndpointRouteBuilder MapFleetEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/fleet").WithTags("Fleet").RequireAuthorization("Operations");
        group.MapGet("/types", Types);
        group.MapPost("/types", CreateType);
        group.MapGet("/vehicles", Vehicles);
        group.MapPost("/vehicles", CreateVehicle);
        group.MapPost("/vehicles-status", SetVehicleStatus);
        group.MapPost("/vehicles/{id:guid}/blocks", Block);
        group.MapGet("/availability", Availability);
        return routes;
    }

    private static Guid Actor(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static void Audit(PortalDbContext db, ClaimsPrincipal user, string action, Guid id) =>
        db.AuditEvents.Add(new AuditEvent { ActorUserId = Actor(user), Action = action, ResourceId = id });

    private static async Task<IResult> Types(PortalDbContext db, CancellationToken ct) =>
        Results.Ok(await db.VehicleTypes.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.MaxWeightKg, x.MaxVolumeM3 }).Take(200).ToListAsync(ct));

    private static async Task<IResult> CreateType(VehicleTypeInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var name = input.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || input.MaxWeightKg is <= 0 or > 100000 ||
            input.MaxVolumeM3 is <= 0 or > 1000)
            return Results.BadRequest(new { message = "Modelo o capacidad inválidos." });
        var item = new VehicleType { Name = name, MaxWeightKg = input.MaxWeightKg, MaxVolumeM3 = input.MaxVolumeM3 };
        db.VehicleTypes.Add(item);
        Audit(db, user, "fleet.type.created", item.Id);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { return Results.Conflict(new { message = "El tipo ya está registrado." }); }
        return Results.Created($"/api/v1/fleet/types/{item.Id}", new { item.Id, item.Name, item.MaxWeightKg, item.MaxVolumeM3 });
    }

    private static async Task<IResult> Vehicles(PortalDbContext db, int? page, CancellationToken ct)
    {
        var offset = Math.Clamp(page ?? 1, 1, 10000) - 1;
        var items = await db.Vehicles.AsNoTracking().OrderBy(x => x.Plate).Skip(offset * 50).Take(51)
            .Select(x => new { x.Id, x.Plate, x.State, x.IsActive, x.TypeId, Model = x.Type.Name, x.Type.MaxWeightKg, x.Type.MaxVolumeM3 })
            .ToListAsync(ct);
        return Results.Ok(new { items = items.Take(50), hasMore = items.Count > 50 });
    }

    private static async Task<IResult> CreateVehicle(VehicleInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        var plate = input.Plate?.Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "");
        if (plate is null || plate.Length is < 4 or > 12 || !plate.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9')
            || !await db.VehicleTypes.AnyAsync(x => x.Id == input.TypeId && x.IsActive, ct))
            return Results.BadRequest(new { message = "Placa o tipo de unidad inválido." });
        var item = new Vehicle { Plate = plate, TypeId = input.TypeId };
        db.Vehicles.Add(item);
        Audit(db, user, "fleet.vehicle.created", item.Id);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { return Results.Conflict(new { message = "La placa ya está registrada." }); }
        return Results.Created($"/api/v1/fleet/vehicles/{item.Id}", new { item.Id, item.Plate, item.TypeId, item.State });
    }

    private static async Task<IResult> SetVehicleStatus(VehicleStatusInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (input.Id == Guid.Empty || input.IsActive is null) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.vehicles WHERE "Id" = {input.Id} FOR UPDATE""", ct);
        var vehicle = await db.Vehicles.Include(v => v.Type).SingleOrDefaultAsync(v => v.Id == input.Id, ct);
        if (vehicle is null) return Results.NotFound();
        var active = input.IsActive.Value;
        if (vehicle.IsActive == active) return Results.NoContent();
        if (!active && (vehicle.State != "available" ||
            await db.VehicleBlocks.AnyAsync(b => b.VehicleId == vehicle.Id && b.IsActive && b.EndsAt > DateTimeOffset.UtcNow, ct)))
            return Results.Conflict(new { message = "La unidad tiene una asignación, mantenimiento o reserva vigente. Resuélvela antes de darla de baja." });
        if (active && !vehicle.Type.IsActive)
            return Results.Conflict(new { message = "El tipo de vehículo está inactivo." });
        vehicle.IsActive = active;
        vehicle.State = active ? "available" : "inactive";
        Audit(db, user, active ? "fleet.vehicle.reactivated" : "fleet.vehicle.deactivated", vehicle.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }
    private static bool ValidWindow(DateTimeOffset start, DateTimeOffset end) =>
        start < end && end - start <= TimeSpan.FromDays(90) && start >= DateTimeOffset.UtcNow.AddDays(-1);

    private static async Task<IResult> Block(Guid id, VehicleBlockInput input, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (!ValidWindow(input.StartsAt, input.EndsAt) || input.Kind is not ("service" or "maintenance" or "reservation"))
            return Results.BadRequest(new { message = "Ventana o categoría inválida." });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // All reservation paths must acquire the vehicle row before checking the calendar.
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.vehicles WHERE "Id" = {id} FOR UPDATE""", ct);
        if (!await db.Vehicles.AnyAsync(v => v.Id == id && v.IsActive, ct)) return Results.NotFound();
        var start = input.StartsAt.ToUniversalTime();
        var end = input.EndsAt.ToUniversalTime();
        if (await db.VehicleBlocks.AnyAsync(x => x.IsActive && x.VehicleId == id && x.StartsAt < end && x.EndsAt > start, ct))
            return Results.Conflict(new { message = "La unidad no está disponible durante ese intervalo." });
        var block = new VehicleBlock { VehicleId = id, StartsAt = start, EndsAt = end, Kind = input.Kind, CreatedBy = Actor(user) };
        db.VehicleBlocks.Add(block);
        Audit(db, user, "fleet.block.created", block.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Created($"/api/v1/fleet/vehicles/{id}/blocks/{block.Id}", new { block.Id, block.VehicleId, block.StartsAt, block.EndsAt, block.Kind });
    }

    private static async Task<IResult> Availability(DateTimeOffset start, DateTimeOffset end, decimal weightKg, decimal volumeM3,
        PortalDbContext db, CancellationToken ct)
    {
        if (!ValidWindow(start, end) || weightKg < 0 || volumeM3 < 0) return Results.BadRequest();
        var startsAt = start.ToUniversalTime();
        var endsAt = end.ToUniversalTime();
        var items = await db.Vehicles.AsNoTracking().Where(v => v.IsActive && v.Type.IsActive && v.State == "available" &&
            v.Type.MaxWeightKg >= weightKg && v.Type.MaxVolumeM3 >= volumeM3 &&
            !db.VehicleBlocks.Any(b => b.VehicleId == v.Id && b.IsActive && b.StartsAt < endsAt && b.EndsAt > startsAt))
            .OrderBy(v => v.Type.MaxWeightKg).ThenBy(v => v.Plate).Take(100)
            .Select(v => new { v.Id, v.Plate, Model = v.Type.Name, v.Type.MaxWeightKg, v.Type.MaxVolumeM3 })
            .ToListAsync(ct);
        return Results.Ok(items);
    }
}