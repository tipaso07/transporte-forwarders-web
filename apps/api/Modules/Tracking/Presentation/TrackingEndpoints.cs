using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Presentation;
using TransporteForwarders.Api.Modules.Tracking.Domain;

namespace TransporteForwarders.Api.Modules.Tracking.Presentation;

public static class TrackingEndpoints
{
    public const string LookupPath = "/api/v1/tracking/lookup";
    private static readonly byte[] MissingHash = new byte[32];
    private static readonly string[] PublicEvents =
        ["orders.state.cargo_picked_up", "orders.state.in_transit", "orders.state.delivered"];

    public sealed record LookupInput(string? Code, string? Key, string? TurnstileToken);
    public sealed record CredentialInput(int? Version);

    public static string WebOrigin(IConfiguration configuration, bool development) =>
        configuration["Tracking:WebOrigin"] ?? (development ? "http://localhost:3000" : "https://transfwd.pe");

    private static bool IsEnabled(IConfiguration configuration, IWebHostEnvironment environment) =>
        configuration.GetValue<bool>("Tracking:Enabled") &&
        (environment.IsDevelopment() ||
         (Uri.TryCreate(WebOrigin(configuration, false), UriKind.Absolute, out var origin) &&
          origin.Scheme == Uri.UriSchemeHttps &&
          string.Equals(origin.GetLeftPart(UriPartial.Authority), WebOrigin(configuration, false), StringComparison.Ordinal) &&
          string.Equals(origin.Host, configuration["Tracking:TurnstileHostname"], StringComparison.OrdinalIgnoreCase) &&
          !string.IsNullOrWhiteSpace(configuration["Tracking:TurnstileSecret"])));

    public static IEndpointRouteBuilder MapTrackingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/tracking").WithTags("Tracking");
        group.MapGet("/availability", (IConfiguration config, IWebHostEnvironment environment) =>
        {
            var available = IsEnabled(config, environment);
            return Results.Ok(new
            {
                available,
                message = available ? "Seguimiento disponible." : "El seguimiento aún no está disponible."
            });
        }).AllowAnonymous();
        group.MapPost("/lookup", Lookup).AllowAnonymous().RequireRateLimiting("tracking");

        var credentials = endpoints.MapGroup("/api/v1/orders/{code}/tracking-credential")
            .RequireAuthorization("Operations").WithTags("Tracking");
        credentials.MapGet("", Status);
        credentials.MapPost("/rotate", Rotate).RequireRateLimiting("quote");
        credentials.MapPost("/revoke", Revoke).RequireRateLimiting("quote");
        return endpoints;
    }

    private static async Task<IResult> Lookup(LookupInput input, PortalDbContext db,
        IConfiguration config, IWebHostEnvironment environment, TurnstileVerifier turnstile, CancellationToken ct)
    {
        if (!IsEnabled(config, environment))
            return Results.Json(new { message = "El seguimiento aún no está disponible." }, statusCode: 503);

        var key = input.Key?.Trim();
        if (!TrackingCode.TryParse(input.Code, out var number) || key is not { Length: 43 } ||
            !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            return InvalidCredentials();

        if (!await turnstile.VerifyTrackingAsync(input.TurnstileToken, ct))
            return Results.BadRequest(new { message = "No se pudo verificar la consulta. Inténtalo nuevamente." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var order = await db.TrackingCredentials.AsNoTracking()
            .Where(c => c.Order.Number == number && c.Order.Company.IsActive)
            .Select(c => new
            {
                c.OrderId, c.SecretHash, c.ExpiresAt, c.RevokedAt,
                c.Order.State, c.Order.PickupDate, c.Order.DeliveryDate
            })
            .SingleOrDefaultAsync(ct);

        var matches = CryptographicOperations.FixedTimeEquals(Hash(key), order?.SecretHash ?? MissingHash);
        if (!matches || order is null || order.RevokedAt is not null || order.ExpiresAt <= DateTimeOffset.UtcNow)
            return InvalidCredentials();

        var publicState = PublicState(order.State);
        var allowed = publicState switch
        {
            "delivered" => PublicEvents,
            "in_transit" => PublicEvents[..2],
            "cargo_picked_up" => PublicEvents[..1],
            _ => []
        };
        var events = await db.WorkflowEvents.AsNoTracking()
            .Where(e => e.OrderId == order.OrderId && allowed.Contains(e.Action) &&
                !db.WorkflowEvents.Any(later => later.OrderId == e.OrderId && later.Action == e.Action && later.OccurredAt > e.OccurredAt))
            .OrderBy(e => e.OccurredAt).ThenBy(e => e.Id)
            .Select(e => new { e.Action, e.OccurredAt }).Take(12).ToListAsync(ct);
        await transaction.CommitAsync(ct);

        return Results.Ok(new
        {
            code = "TF-" + number.ToString("D6", CultureInfo.InvariantCulture),
            state = publicState,
            scheduledPickup = order.PickupDate,
            scheduledDelivery = order.DeliveryDate,
            milestones = events.DistinctBy(e => e.Action).Select(e => new
            {
                state = PublicState(e.Action["orders.state.".Length..]),
                date = DateOnly.FromDateTime(e.OccurredAt.UtcDateTime.AddHours(-5))
            }),
            supportPath = "/contacto"
        });
    }

    private static async Task<IResult> Status(string code, PortalDbContext db, CancellationToken ct)
    {
        if (!TrackingCode.TryParse(code, out var number)) return Results.NotFound();
        var order = await db.TransportOrders.AsNoTracking().Where(o => o.Number == number)
            .Select(o => new { o.Id }).SingleOrDefaultAsync(ct);
        if (order is null) return Results.NotFound();
        var credential = await db.TrackingCredentials.AsNoTracking().SingleOrDefaultAsync(c => c.OrderId == order.Id, ct);
        return Results.Ok(CredentialStatus(credential));
    }

    private static Task<IResult> Rotate(string code, CredentialInput input, ClaimsPrincipal actor,
        PortalDbContext db, CancellationToken ct) => Change(code, input, actor, db, revoke: false, ct);

    private static Task<IResult> Revoke(string code, CredentialInput input, ClaimsPrincipal actor,
        PortalDbContext db, CancellationToken ct) => Change(code, input, actor, db, revoke: true, ct);

    private static async Task<IResult> Change(string code, CredentialInput input, ClaimsPrincipal actor,
        PortalDbContext db, bool revoke, CancellationToken ct)
    {
        if (!TrackingCode.TryParse(code, out var number)) return Results.NotFound();
        if (input.Version is null or < 0) return Results.BadRequest();
        var actorId = Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Lock the order even when it has no credential yet, so two initial issues cannot both succeed.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM tf.transport_orders WHERE "Number" = {number} FOR UPDATE""", ct);
        var order = await db.TransportOrders.AsNoTracking().Where(o => o.Number == number)
            .Select(o => new { o.Id, o.CompanyId }).SingleOrDefaultAsync(ct);
        if (order is null) return Results.NotFound();

        var item = await db.TrackingCredentials.SingleOrDefaultAsync(c => c.OrderId == order.Id, ct);
        if (input.Version != (item?.Version ?? 0))
            return Results.Conflict(new { message = "La clave ya cambió. Vuelve a consultar su estado." });
        if (revoke && (item is null || item.RevokedAt is not null)) return Results.NoContent();

        var now = DateTimeOffset.UtcNow;
        string? key = null;
        if (revoke)
        {
            item!.RevokedAt = now;
        }
        else
        {
            key = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            if (item is null)
            {
                item = new OrderTrackingCredential { OrderId = order.Id };
                db.TrackingCredentials.Add(item);
            }
            item.SecretHash = Hash(key);
            item.IssuedAt = now;
            item.ExpiresAt = now.AddDays(30);
            item.RevokedAt = null;
        }

        item!.Version++;
        db.AuditEvents.Add(new AuditEvent
        {
            CompanyId = order.CompanyId, ResourceId = order.Id, ActorUserId = actorId,
            Action = revoke ? "orders.tracking.revoked" : "orders.tracking.rotated", OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return revoke ? Results.NoContent() : Results.Ok(new { key, item.ExpiresAt, item.Version });
    }

    private static object CredentialStatus(OrderTrackingCredential? item) => new
    {
        active = item is { RevokedAt: null } && item.ExpiresAt > DateTimeOffset.UtcNow,
        expiresAt = item?.ExpiresAt,
        version = item?.Version ?? 0
    };

    private static IResult InvalidCredentials() =>
        Results.NotFound(new { message = "El código o la clave de seguimiento no son válidos." });

    private static byte[] Hash(string key) => SHA256.HashData(Encoding.ASCII.GetBytes(key));

    private static string PublicState(string state) => state switch
    {
        "cargo_picked_up" => "cargo_picked_up",
        "in_transit" or "at_destination" => "in_transit",
        "delivered" => "delivered",
        "cancelled" => "cancelled",
        _ => "pending_pickup"
    };
}
