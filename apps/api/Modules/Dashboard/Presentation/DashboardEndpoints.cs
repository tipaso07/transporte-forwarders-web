using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Identity.Domain;

namespace TransporteForwarders.Api.Modules.Dashboard.Presentation;

public static class DashboardEndpoints
{
    private static readonly string[] ActiveStates =
        ["service_confirmed", "pickup_scheduled", "unit_assigned", "cargo_picked_up", "in_transit", "at_destination"];
    private static readonly string[] TransitStates = ["in_transit", "at_destination"];

    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/dashboard/metrics", Metrics)
            .RequireAuthorization()
            .WithTags("Dashboard");
        return endpoints;
    }

    private static async Task<IResult> Metrics(ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        if (actor.IsInRole(PortalRoles.Driver)) return Results.Forbid();

        var now = DateTimeOffset.UtcNow;
        var limaNow = now.ToOffset(TimeSpan.FromHours(-5));
        var today = DateOnly.FromDateTime(limaNow.DateTime);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1);
        var startsAt = new DateTimeOffset(monthStart.ToDateTime(TimeOnly.MinValue), limaNow.Offset).ToUniversalTime();

        if (actor.IsInRole(PortalRoles.Administrator))
        {
            var companies = await db.Companies.CountAsync(c => c.IsActive, ct);
            var activeUsers = await db.Users.CountAsync(u => u.IsActive && u.EmailConfirmed, ct);
            var roleCount = await db.Roles.CountAsync(ct);
            var auditEvents = await db.AuditEvents.CountAsync(e => e.OccurredAt >= startsAt && e.OccurredAt <= now, ct);
            return Results.Ok(new { asOf = today, monthStart, monthEndExclusive = monthEnd, companies, activeUsers, roleCount, auditEvents });
        }

        if (actor.IsInRole(PortalRoles.Operations))
        {
            var workload = await db.TransportOrders.AsNoTracking()
                .Where(o => o.State == "request_registered" || ActiveStates.Contains(o.State))
                .GroupBy(o => o.State)
                .Select(g => new { State = g.Key, Count = g.Count() }).ToListAsync(ct);
            var awaitingAction = workload.Where(x => x.State is "request_registered" or "service_confirmed" or "pickup_scheduled")
                .Sum(x => x.Count);
            var inTransit = workload.Where(x => TransitStates.Contains(x.State)).Sum(x => x.Count);
            var availableVehicles = await db.Vehicles.CountAsync(v =>
                v.IsActive && v.Type.IsActive && v.State == "available" &&
                !db.VehicleBlocks.Any(b => b.VehicleId == v.Id && b.IsActive && b.StartsAt <= now && b.EndsAt > now) &&
                !db.TransportOrders.Any(o => o.VehicleId == v.Id &&
                    ((o.DeliveryDate < today && o.State != "delivered" && o.State != "cancelled") ||
                     o.State == "cargo_picked_up" || TransitStates.Contains(o.State))), ct);
            var pendingQuotes = await db.QuoteRequests.CountAsync(q => q.State == "pending" && q.PickupDate >= today, ct);
            return Results.Ok(new { asOf = today, monthStart, monthEndExclusive = monthEnd, awaitingAction, availableVehicles, inTransit, pendingQuotes });
        }

        var userId = Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var companyId = await db.Memberships.AsNoTracking()
            .Where(m => m.UserId == userId && m.IsActive && m.Company.IsActive)
            .Select(m => (Guid?)m.CompanyId).SingleOrDefaultAsync(ct);
        if (companyId is not Guid company) return Results.Forbid();

        var ownOrders = db.TransportOrders.AsNoTracking().Where(o => o.CompanyId == company);
        var states = await ownOrders.Where(o => ActiveStates.Contains(o.State))
            .GroupBy(o => o.State).Select(g => new { State = g.Key, Count = g.Count() }).ToListAsync(ct);
        var activeOrders = states.Sum(x => x.Count);
        var transitOrders = states.Where(x => TransitStates.Contains(x.State)).Sum(x => x.Count);
        var deliveredOrders = await ownOrders.CountAsync(o => o.State == "delivered" &&
            db.WorkflowEvents.Any(e => e.OrderId == o.Id && e.Action == "orders.state.delivered" &&
                e.OccurredAt >= startsAt && e.OccurredAt <= now), ct);
        var quotes = await db.QuoteRequests.CountAsync(q => q.CompanyId == company && q.PickupDate >= today &&
            (q.State == "pending" || ((q.State == "approved" || q.State == "accepted") && q.OfferValidUntil >= today)), ct);
        return Results.Ok(new { asOf = today, monthStart, monthEndExclusive = monthEnd, activeOrders, inTransit = transitOrders, deliveredOrders, pendingQuotes = quotes });
    }
}
