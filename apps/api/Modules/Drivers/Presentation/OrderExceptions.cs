using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.OrderRecords.Presentation;
using TransporteForwarders.Api.Modules.Quotes.Domain;
using static TransporteForwarders.Api.Modules.Quotes.Presentation.QuoteEndpoints;

namespace TransporteForwarders.Api.Modules.Drivers.Presentation;

public static partial class DriverEndpoints
{
    public sealed record ExceptionInput(Guid Id, int Version, string? Reason,
        DateOnly? PickupDate, DateOnly? DeliveryDate, Guid? IncidentId);

    private static void MapExceptions(RouteGroupBuilder group)
    {
        var exceptions = group.MapGroup("").RequireAuthorization("Operations").RequireRateLimiting("quote");
        exceptions.MapPost("/cancel", (ExceptionInput input, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct) =>
            ApplyException("cancel", input, actor, db, ct));
        exceptions.MapPost("/reschedule", (ExceptionInput input, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct) =>
            ApplyException("reschedule", input, actor, db, ct));
        exceptions.MapPost("/correct", (ExceptionInput input, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct) =>
            ApplyException("correct", input, actor, db, ct));
        exceptions.MapPost("/resolve-incident", (ExceptionInput input, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct) =>
            ApplyException("resolve-incident", input, actor, db, ct));
    }

    private static async Task<IResult> ApplyException(string action, ExceptionInput input, ClaimsPrincipal actor,
        PortalDbContext db, CancellationToken ct)
    {
        var reason = Text(input.Reason);
        if (input.Id == Guid.Empty || input.Version < 1 || reason.Length is < 1 or > 300 || reason.Contains('\0'))
            return Results.BadRequest(new { message = "Indica el motivo de esta acción." });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var order = await LockOrder(db, input.Id, ct);
        if (order is null) return Results.NotFound();
        if (order.Version != input.Version) return Conflict("El pedido cambió. Vuelve a consultarlo.");

        IResult? rejection;
        switch (action)
        {
            case "cancel":
            case "reschedule":
                rejection = await ChangeReservation(action, input, reason, actor, order, db, ct);
                break;
            case "correct":
                rejection = CorrectMilestone(reason, actor, order, db);
                break;
            default:
                rejection = await ResolveIncident(input.IncidentId, reason, actor, order, db, ct);
                break;
        }
        if (rejection is not null) return rejection;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new { order.State, order.Version });
    }

    private static async Task<IResult?> ChangeReservation(string action, ExceptionInput input, string reason,
        ClaimsPrincipal actor, TransportOrder order, PortalDbContext db, CancellationToken ct)
    {
        if (!OrderRecordsAccess.BeforePickup(order.State))
            return Conflict("Esta acción solo está disponible antes de recoger la carga.");

        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.vehicles WHERE "Id" = {order.VehicleId} FOR UPDATE""", ct);
        var block = await db.VehicleBlocks.SingleOrDefaultAsync(b => b.Id == order.VehicleBlockId &&
            b.VehicleId == order.VehicleId && b.Kind == "reservation" && b.IsActive, ct);
        if (block is null) return Conflict("La reserva de la unidad requiere revisión.");

        var before = new { order.State, order.PickupDate, order.DeliveryDate, order.DriverId };
        if (action == "cancel")
        {
            block.IsActive = false;
            order.State = "cancelled";
        }
        else
        {
            var today = Today;
            if (input.PickupDate is not DateOnly pickup || input.DeliveryDate is not DateOnly delivery ||
                pickup < today || delivery < pickup || delivery > today.AddDays(90) ||
                (pickup == order.PickupDate && delivery == order.DeliveryDate))
                return Results.BadRequest(new { message = "Selecciona nuevas fechas válidas para el recojo y la entrega." });
            if (await db.QuoteRequests.AnyAsync(q => q.Id == order.QuoteId && q.SpotOpportunityId != null, ct))
                return Conflict("Un pedido Spot requiere una nueva revisión comercial para cambiar sus fechas.");

            var start = StartOfDay(pickup).ToUniversalTime();
            var end = StartOfDay(delivery.AddDays(1)).ToUniversalTime();
            if (!await db.Vehicles.AnyAsync(v => v.Id == order.VehicleId && v.IsActive && v.State == "available" && v.Type.IsActive, ct) ||
                await db.VehicleBlocks.AnyAsync(b => b.VehicleId == order.VehicleId && b.Id != block.Id && b.IsActive &&
                    b.StartsAt < end && b.EndsAt > start, ct) ||
                await db.TransportOrders.AnyAsync(o => o.VehicleId == order.VehicleId && o.Id != order.Id &&
                    !Completed.Contains(o.State) && o.DeliveryDate < today, ct))
                return Conflict("La unidad no está disponible para las nuevas fechas.");

            order.PickupDate = pickup;
            order.DeliveryDate = delivery;
            block.StartsAt = start;
            block.EndsAt = end;
            if (order.State == "unit_assigned")
            {
                order.DriverId = null;
                order.State = "pickup_scheduled";
            }
        }

        var opportunities = await db.SpotOpportunities.Where(o => o.SourceOrderId == order.Id && o.State == "published").ToListAsync(ct);
        foreach (var item in opportunities)
        {
            item.State = "withdrawn";
            db.AuditEvents.Add(new AuditEvent { Action = "spot.withdrawn", CompanyId = order.CompanyId,
                ResourceId = item.Id, ActorUserId = Actor(actor) });
        }
        order.Version++;
        Event(db, actor, order, action == "cancel" ? "orders.state.cancelled" : "orders.schedule.changed",
            new { before, order.State, order.PickupDate, order.DeliveryDate, reason, order.Version });
        return null;
    }

    private static IResult? CorrectMilestone(string reason, ClaimsPrincipal actor, TransportOrder order, PortalDbContext db)
    {
        var previous = order.State switch
        {
            "cargo_picked_up" => "unit_assigned",
            "in_transit" => "cargo_picked_up",
            _ => null
        };
        if (previous is null || order.DriverId is null)
            return Conflict("Solo se puede corregir el último hito de un traslado activo.");

        var before = order.State;
        order.State = previous;
        order.Version++;
        Event(db, actor, order, "orders.state.corrected", new { before, after = previous, reason, order.Version });
        return null;
    }

    private static async Task<IResult?> ResolveIncident(Guid? incidentId, string reason, ClaimsPrincipal actor,
        TransportOrder order, PortalDbContext db, CancellationToken ct)
    {
        if (incidentId is null || incidentId == Guid.Empty) return Results.BadRequest();
        if (!await db.WorkflowEvents.AnyAsync(e => e.Id == incidentId && e.OrderId == order.Id &&
            e.Action == "orders.incident.reported", ct)) return Results.NotFound();
        var link = JsonSerializer.Serialize(new { incidentId });
        if (await db.WorkflowEvents.AnyAsync(e => e.OrderId == order.Id && e.Action == "orders.incident.resolved" &&
            EF.Functions.JsonContains(e.Snapshot, link), ct)) return Conflict("Esta incidencia ya fue resuelta.");
        order.Version++;
        Event(db, actor, order, "orders.incident.resolved", new { incidentId, reason, order.Version });
        return null;
    }
}
