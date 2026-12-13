using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Quotes.Domain;

namespace TransporteForwarders.Api.Modules.OrderRecords.Presentation;

internal static class OrderRecordsAccess
{
    internal static Guid Actor(ClaimsPrincipal actor) => Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);
    internal static bool Operations(ClaimsPrincipal actor) => actor.IsInRole(PortalRoles.Operations);

    internal static IQueryable<TransportOrder> Orders(PortalDbContext db, ClaimsPrincipal actor)
    {
        if (Operations(actor)) return db.TransportOrders;
        if (actor.IsInRole(PortalRoles.Driver) || actor.IsInRole(PortalRoles.Administrator))
            return db.TransportOrders.Where(_ => false);
        var userId = Actor(actor);
        return db.TransportOrders.Where(o => db.Memberships.Any(m =>
            m.UserId == userId && m.CompanyId == o.CompanyId && m.IsActive && m.Company.IsActive));
    }

    internal static Task<int> LockOrder(PortalDbContext db, Guid orderId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.transport_orders WHERE "Id" = {orderId} FOR UPDATE""", ct);

    internal static bool BeforePickup(string state) =>
        state is "request_registered" or "service_confirmed" or "pickup_scheduled" or "unit_assigned";

    internal static IResult Conflict(string message) => Results.Conflict(new { message });
}
