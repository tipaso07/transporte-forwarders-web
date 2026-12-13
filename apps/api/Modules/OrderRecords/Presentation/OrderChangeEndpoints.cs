using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.OrderRecords.Domain;
using TransporteForwarders.Api.Modules.Quotes.Domain;
using static TransporteForwarders.Api.Modules.OrderRecords.Presentation.OrderRecordsAccess;

namespace TransporteForwarders.Api.Modules.OrderRecords.Presentation;

public static class OrderChangeEndpoints
{
    private const int PageSize = 15;
    private const int MaxEvents = 24;
    public sealed record CreateInput(Guid RequestKey, string? Field, string? ProposedValue, string? Message);
    public sealed record ActionInput(Guid Id, int Version, string? Action, string? Message);

    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/changes", List);
        group.MapPost("/changes", Create).RequireRateLimiting("quote");
        group.MapPost("/changes-action", ApplyAction).RequireRateLimiting("quote");
    }

    private static async Task<IResult> List(Guid orderId, int? page, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        if (!await Orders(db, actor).AnyAsync(o => o.Id == orderId, ct)) return Results.NotFound();
        var skip = (Math.Clamp(page ?? 1, 1, 10000) - 1) * PageSize;
        var items = await db.OrderChanges.AsNoTracking().Where(x => x.OrderId == orderId)
            .OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.Id).Skip(skip).Take(PageSize + 1)
            .Select(x => new
            {
                x.Id, x.Field, x.ProposedValue, x.State, x.Version, x.UpdatedAt,
                Events = x.Events.OrderBy(e => e.Version).Select(e => new { e.Version, e.Action, e.Message, e.At }).ToList()
            }).ToListAsync(ct);
        return Results.Ok(new { items = items.Take(PageSize), hasMore = items.Count > PageSize });
    }

    private static async Task<IResult> Create(Guid orderId, CreateInput input, ClaimsPrincipal actor, PortalDbContext db,
        CancellationToken ct)
    {
        if (Operations(actor)) return Results.Forbid();
        var field = input.Field;
        var value = input.ProposedValue?.Trim() ?? "";
        var message = input.Message?.Trim() ?? "";
        var max = field switch { "clientReference" => 100, "pickupAddress" or "deliveryAddress" => 300, _ => 0 };
        if (input.RequestKey == Guid.Empty || value.Length < 1 || value.Length > max || message.Length is < 1 or > 600 ||
            value.Any(char.IsControl))
            return Results.BadRequest(new { message = "Revisa el dato propuesto y explica el motivo del cambio." });

        var scope = Orders(db, actor);
        if (!await scope.AnyAsync(o => o.Id == orderId, ct)) return Results.NotFound();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockOrder(db, orderId, ct);
        var order = await scope.SingleOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null) return Results.NotFound();
        var userId = Actor(actor);
        var existing = await db.OrderChanges.AsNoTracking().Where(c => c.OrderId == orderId &&
            c.RequestedBy == userId && c.RequestKey == input.RequestKey).Select(c => new { c.Id, c.Field, c.ProposedValue })
            .SingleOrDefaultAsync(ct);
        if (existing is not null)
            return existing.Field == field && existing.ProposedValue == value ? Results.Ok(new { existing.Id })
                : Conflict("Ese identificador ya se usó para otra solicitud.");
        if (!BeforePickup(order.State)) return Conflict("El pedido ya inició el traslado.");
        var original = ReadField(order, field!);
        if (original == value) return Conflict("El dato propuesto ya figura en el pedido.");
        if (await db.OrderChanges.AnyAsync(c => c.OrderId == orderId && c.Field == field &&
            (c.State == "pending" || c.State == "needs_info"), ct))
            return Conflict("Ya hay una solicitud abierta para ese dato.");

        var change = new OrderChange
        {
            OrderId = orderId, RequestedBy = userId, RequestKey = input.RequestKey,
            Field = field!, OriginalValue = original, ProposedValue = value
        };
        db.OrderChanges.Add(change);
        Record(db, order, change, userId, "created", message);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Created($"/api/v1/order-records/{orderId}/changes", new { change.Id });
    }

    private static async Task<IResult> ApplyAction(Guid orderId, ActionInput input, ClaimsPrincipal actor, PortalDbContext db,
        CancellationToken ct)
    {
        var action = input.Action;
        var message = input.Message?.Trim() ?? "";
        if (input.Id == Guid.Empty || input.Version < 1 || action is not ("approve" or "reject" or "ask" or "reply" or "withdraw") ||
            message.Length > 600 || (action is "reject" or "ask" or "reply" && message.Length == 0))
            return Results.BadRequest(new { message = "Revisa la acción y el comentario." });

        var ops = Operations(actor);
        if (ops != (action is "approve" or "reject" or "ask")) return Results.Forbid();
        var scope = Orders(db, actor);
        if (!await scope.AnyAsync(o => o.Id == orderId, ct)) return Results.NotFound();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockOrder(db, orderId, ct);
        var order = await scope.SingleOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null) return Results.NotFound();
        var change = await db.OrderChanges.SingleOrDefaultAsync(c => c.Id == input.Id && c.OrderId == orderId, ct);
        if (change is null) return Results.NotFound();
        if (change.Version != input.Version || change.State is not ("pending" or "needs_info"))
            return Conflict("La solicitud ya cambió. Vuelve a consultarla.");

        var next = action switch
        {
            "approve" when change.State == "pending" => "approved",
            "reject" => "rejected",
            "ask" when change.State == "pending" && change.Version < MaxEvents - 1 => "needs_info",
            "reply" when change.State == "needs_info" => "pending",
            "withdraw" => "withdrawn",
            _ => null
        };
        if (next is null) return Conflict("La acción no corresponde al estado actual.");
        var userId = Actor(actor);
        if (action == "approve")
        {
            if (!BeforePickup(order.State) || ReadField(order, change.Field) != change.OriginalValue)
                return Conflict("El pedido o el dato original cambió. Revisa el pedido antes de resolver la solicitud.");
            WriteField(order, change.Field, change.ProposedValue);
            order.Version++;
            db.WorkflowEvents.Add(new WorkflowEvent
            {
                QuoteId = order.QuoteId, OrderId = orderId, ActorUserId = userId, Action = "orders.details.change_approved",
                Snapshot = JsonSerializer.Serialize(new
                {
                    change.Id, change.Field, before = change.OriginalValue, after = change.ProposedValue, order.Version
                })
            });
        }
        change.Version++;
        change.State = next;
        change.UpdatedAt = DateTimeOffset.UtcNow;
        Record(db, order, change, userId, action, message);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    private static void Record(PortalDbContext db, TransportOrder order, OrderChange change, Guid actor, string action, string message)
    {
        db.OrderChangeEvents.Add(new OrderChangeEvent
        {
            ChangeId = change.Id, ActorId = actor, Action = action, Message = message, Version = change.Version, At = change.UpdatedAt
        });
        db.AuditEvents.Add(new AuditEvent
        {
            ResourceId = change.Id, CompanyId = order.CompanyId, ActorUserId = actor, Action = "orders.change." + action
        });
    }

    private static string ReadField(TransportOrder order, string field) => field switch
    {
        "clientReference" => order.ClientReference,
        "pickupAddress" => order.PickupAddress,
        "deliveryAddress" => order.DeliveryAddress,
        _ => throw new InvalidOperationException("Unsupported order change field.")
    };

    private static void WriteField(TransportOrder order, string field, string value)
    {
        switch (field)
        {
            case "clientReference": order.ClientReference = value; break;
            case "pickupAddress": order.PickupAddress = value; break;
            case "deliveryAddress": order.DeliveryAddress = value; break;
            default: throw new InvalidOperationException("Unsupported order change field.");
        }
    }
}
