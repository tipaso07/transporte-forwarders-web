using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Drivers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Identity.Presentation;
using TransporteForwarders.Api.Modules.Quotes.Domain;

namespace TransporteForwarders.Api.Modules.Drivers.Presentation;

public sealed record DriverInviteInput(string Email, string Name);
public sealed record DriverActivateInput(string Token, string Password, string? TurnstileToken);
public sealed record DriverStatusInput(Guid Id, bool? IsActive);
public sealed record OrderStepInput(Guid Id, int Version);
public sealed record AssignDriverInput(Guid Id, int Version, Guid DriverId, string? Reason);
public sealed record IncidentInput(Guid Id, int Version, string Reason);

public static partial class DriverEndpoints
{
    private static readonly string[] DriverStates = ["unit_assigned", "cargo_picked_up", "in_transit", "at_destination"];
    private static readonly string[] Completed = ["delivered", "cancelled"];
    private static Guid Actor(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static string Text(string? value) => (value ?? "").Trim();
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5));
    private static IResult Conflict(string message) => Results.Conflict(new { message });
    private static IResult InvalidInvite() => Results.BadRequest(new { message = "Código inválido o vencido." });
    public static IEndpointRouteBuilder MapDriverEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/drivers").RequireAuthorization().WithTags("Drivers");
        group.MapGet("/accounts", Accounts).RequireAuthorization("ManageDrivers");
        group.MapPost("/invite", Invite).RequireAuthorization("ManageDrivers").RequireRateLimiting("quote");
        group.MapPost("/account-status", Status).RequireAuthorization("ManageDrivers").RequireRateLimiting("quote");
        group.MapGet("/trips", Trips).RequireAuthorization("Driver");
        group.MapPost("/advance", Advance).RequireAuthorization("Driver").RequireRateLimiting("quote");
        group.MapPost("/incident", Incident).RequireAuthorization("Driver").RequireRateLimiting("quote");
        group.MapPost("/prepare", Prepare).RequireAuthorization("Operations").RequireRateLimiting("quote");
        group.MapPost("/assign", Assign).RequireAuthorization("Operations").RequireRateLimiting("quote");
        group.MapGet("/timeline", Timeline);
        MapExceptions(group);
        routes.MapPost("/api/v1/auth/activate-driver", Activate).AllowAnonymous().RequireRateLimiting("login");
        return routes;
    }

    private static async Task<IResult> Accounts(PortalDbContext db, int? page, CancellationToken ct)
    {
        var offset = Math.Clamp(page ?? 1, 1, 10000) - 1;
        var data = await db.Drivers.AsNoTracking().OrderByDescending(d => d.IsActive).ThenBy(d => d.User.FullName).ThenBy(d => d.UserId)
            .Skip(offset * 50).Take(51).Select(d => new { Id = d.UserId, Name = d.User.FullName, d.User.Email, IsActive = d.IsActive && d.User.IsActive }).ToListAsync(ct);
        return Results.Ok(new { items = data.Take(50), hasMore = data.Count > 50 });
    }
    private static async Task<IResult> Invite(DriverInviteInput i, ClaimsPrincipal actor, UserManager<PortalUser> users, PortalDbContext db, CancellationToken ct)
    {
        var email=Text(i.Email); var name=Text(i.Name);
        if(email.Length > 254 || !MailAddress.TryCreate(email,out var address) || address.Address != email || name.Length is < 2 or > 160)
            return Results.BadRequest(new { message = "Revisa nombre y correo." });
        if(await users.FindByEmailAsync(email) is not null) return Conflict("Ya existe una cuenta con ese correo.");
        var normalized=users.NormalizeEmail(email)!;
        var token=WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now=DateTimeOffset.UtcNow;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.DriverInvitations.Where(x=>x.NormalizedEmail==normalized && x.AcceptedAt==null && x.RevokedAt==null)
            .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.RevokedAt,now),ct);
        var invite=new DriverInvitation { Email=email,NormalizedEmail=normalized,Name=name,TokenHash=Hash(token),InvitedBy=Actor(actor),ExpiresAt=now.AddHours(24) };
        db.DriverInvitations.Add(invite);
        db.AuditEvents.Add(new AuditEvent { ActorUserId=Actor(actor),Action="driver.invited",ResourceId=invite.Id });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch(DbUpdateException ex) when(ex.InnerException is Npgsql.PostgresException { SqlState:"23505" }) { return Conflict("Ya existe una invitación. Vuelve a intentarlo."); }
        return Results.Ok(new { invite.Id, invite.ExpiresAt, Token=token });
    }
    private static async Task<IResult> Activate(DriverActivateInput i, UserManager<PortalUser> users, PortalDbContext db, TurnstileVerifier turnstile, CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(i.Token) || i.Token.Length!=43 || string.IsNullOrEmpty(i.Password) || i.Password.Length>256 ||
            !await turnstile.VerifyAsync(i.TurnstileToken,ct)) return InvalidInvite();
        var hash=Hash(i.Token); var now=DateTimeOffset.UtcNow;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var claimed=await db.DriverInvitations.Where(x=>x.TokenHash==hash && x.AcceptedAt==null && x.RevokedAt==null && x.ExpiresAt>now)
            .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.AcceptedAt,now),ct);
        if(claimed!=1) return InvalidInvite();
        var invite=await db.DriverInvitations.AsNoTracking().SingleAsync(x=>x.TokenHash==hash,ct);
        if(await users.FindByEmailAsync(invite.Email) is not null) return InvalidInvite();
        var member=new PortalUser { Email=invite.Email,UserName=invite.Email,FullName=invite.Name,EmailConfirmed=true,LockoutEnabled=true };
        if(!(await users.CreateAsync(member,i.Password)).Succeeded) return Results.BadRequest(new { message="Usa una contraseña de al menos 12 caracteres con mayúscula, minúscula, número y símbolo." });
        if(!(await users.AddToRoleAsync(member,PortalRoles.Driver)).Succeeded) return Results.Problem(statusCode:503);
        db.Drivers.Add(new DriverAccount { UserId=member.Id });
        db.AuditEvents.Add(new AuditEvent { ActorUserId=member.Id,Action="driver.activated",ResourceId=member.Id });
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return Results.NoContent();
    }
    private static async Task<DriverAccount?> LockDriver(PortalDbContext db, Guid id, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.driver_accounts WHERE "UserId" = {id} FOR UPDATE""",ct);
        return await db.Drivers.Include(d=>d.User).SingleOrDefaultAsync(d=>d.UserId==id,ct);
    }
    private static async Task<IResult> Status(DriverStatusInput i, ClaimsPrincipal actor, UserManager<PortalUser> users, PortalDbContext db, CancellationToken ct)
    {
        if(i.IsActive is null) return Results.BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var driver=await LockDriver(db,i.Id,ct);
        if(driver is null) return Results.NotFound();
        if(driver.IsActive==i.IsActive) return Results.NoContent();
        if(i.IsActive.Value && !driver.User.IsActive) return Conflict("La cuenta está deshabilitada.");
        driver.IsActive=i.IsActive.Value;
        if(!(await users.UpdateSecurityStampAsync(driver.User)).Succeeded) return Results.Problem(statusCode:503);
        db.AuditEvents.Add(new AuditEvent { ActorUserId=Actor(actor),Action=driver.IsActive?"driver.reactivated":"driver.deactivated",ResourceId=i.Id });
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Results.NoContent();
    }
    private static async Task<TransportOrder?> LockOrder(PortalDbContext db, Guid id, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.transport_orders WHERE "Id" = {id} FOR UPDATE""",ct);
        return await db.TransportOrders.SingleOrDefaultAsync(o=>o.Id==id,ct);
    }
    private static void Event(PortalDbContext db, ClaimsPrincipal actor, TransportOrder o, string action, object snapshot)
    {
        db.WorkflowEvents.Add(new WorkflowEvent { QuoteId=o.QuoteId,OrderId=o.Id,ActorUserId=Actor(actor),Action=action,Snapshot=JsonSerializer.Serialize(snapshot) });
        db.AuditEvents.Add(new AuditEvent { CompanyId=o.CompanyId,ActorUserId=Actor(actor),ResourceId=o.Id,Action=action });
    }
    private static async Task<IResult> Prepare(OrderStepInput i, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var o=await LockOrder(db,i.Id,ct);
        if(o is null)return Results.NotFound();
        var next=o.State switch {"request_registered"=>"service_confirmed","service_confirmed"=>"pickup_scheduled",_=>null};
        if(o.Version!=i.Version || next is null)return Conflict("El pedido cambió o no corresponde este hito.");
        var before=o.State;o.State=next;o.Version++;
        Event(db,actor,o,"orders.state."+next,new { before,after=next,o.Version });
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return Results.Ok(new { o.State,o.Version });
    }
    private static async Task<IResult> Assign(AssignDriverInput i, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var o=await LockOrder(db,i.Id,ct);
        if(o is null)return Results.NotFound();
        var reason=Text(i.Reason);
        if(o.Version!=i.Version || (o.State!="pickup_scheduled"&&!DriverStates.Contains(o.State)))return Conflict("El pedido no admite una asignación en este momento.");
        if(o.DriverId==i.DriverId)return Results.NoContent();
        if(o.DriverId.HasValue && (reason.Length is < 1 or > 300))return Results.BadRequest(new { message="Indica por qué se reemplaza al conductor." });
        var driver=await LockDriver(db,i.DriverId,ct);
        if(driver is null || !driver.IsActive || !driver.User.IsActive)return Conflict("El conductor no está activo.");
        if(await db.TransportOrders.AnyAsync(x=>x.Id!=o.Id && x.DriverId==i.DriverId && !Completed.Contains(x.State) &&
            (x.PickupDate<=o.DeliveryDate && x.DeliveryDate>=o.PickupDate || x.State=="cargo_picked_up" || x.State=="in_transit" || x.State=="at_destination"),ct))
            return Conflict("El conductor tiene otro viaje que coincide con estas fechas o está en curso.");
        var before=o.DriverId;var previous=o.State;
        o.DriverId=i.DriverId;if(o.State=="pickup_scheduled")o.State="unit_assigned";o.Version++;
        Event(db,actor,o,previous=="pickup_scheduled"?"orders.state.unit_assigned":"orders.driver.reassigned",new { previousDriver=before,driver=o.DriverId,before=previous,after=o.State,reason,o.Version });
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Results.Ok(new { o.State,o.Version });
    }
    private static async Task<IResult> Trips(ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        var id=Actor(actor);if(!await db.Drivers.AnyAsync(d=>d.UserId==id&&d.IsActive&&d.User.IsActive,ct))return Results.Forbid();
        var data=await db.TransportOrders.AsNoTracking().Where(o=>o.DriverId==id && DriverStates.Contains(o.State))
            .OrderBy(o=>o.State=="unit_assigned"?1:0).ThenBy(o=>o.PickupDate).ThenBy(o=>o.Id).Take(25)
            .Select(o=>new { o.Id,o.Number,o.Origin,o.Destination,o.PickupDate,o.DeliveryDate,o.PickupAddress,o.DeliveryAddress,o.State,o.Version }).ToListAsync(ct);
        return Results.Ok(new { items=data,today=Today });
    }
    private static async Task<IResult> Advance(OrderStepInput i, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        var id=Actor(actor);
        if(!await db.TransportOrders.AnyAsync(o=>o.Id==i.Id&&o.DriverId==id,ct))return Results.NotFound();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var o=await LockOrder(db,i.Id,ct);
        if(o is null || o.DriverId!=id)return Results.NotFound();
        var driver=await LockDriver(db,id,ct);if(driver is null||!driver.IsActive||!driver.User.IsActive)return Results.Forbid();
        var next=o.State switch {"unit_assigned"=>"cargo_picked_up","cargo_picked_up"=>"in_transit","in_transit" or "at_destination"=>"delivered",_=>null};
        if(o.Version!=i.Version || next is null)return Conflict("El viaje ya cambió. Actualiza la pantalla.");
        if(o.PickupDate>Today)return Conflict("El viaje todavía no está programado para hoy.");
        // A driver cannot start another trip while one is underway, even if the planned calendar has elapsed.
        if(o.State=="unit_assigned" && await db.TransportOrders.AnyAsync(x=>x.Id!=o.Id && x.DriverId==id && (x.State=="cargo_picked_up"||x.State=="in_transit"||x.State=="at_destination"),ct))
            return Conflict("Finaliza el viaje en curso antes de iniciar otro.");
        if(o.State=="unit_assigned")
        {
            if(o.DeliveryDate<Today)return Conflict("La fecha programada terminó. Contacta a Operaciones.");
            await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.vehicles WHERE "Id" = {o.VehicleId} FOR UPDATE""",ct);
            if(!await db.Vehicles.AnyAsync(v=>v.Id==o.VehicleId&&v.IsActive&&v.State=="available",ct) ||
                await db.TransportOrders.AnyAsync(x=>x.Id!=o.Id&&x.VehicleId==o.VehicleId&&(x.State=="cargo_picked_up"||x.State=="in_transit"||x.State=="at_destination"),ct))
                return Conflict("La unidad no está disponible. Contacta a Operaciones.");
        }
        var before=o.State;o.State=next;o.Version++;
        if(next=="delivered")
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.vehicles WHERE "Id" = {o.VehicleId} FOR UPDATE""",ct);
            var block=await db.VehicleBlocks.SingleOrDefaultAsync(b=>b.Id==o.VehicleBlockId,ct);
            if(block is not null)block.IsActive=false;
        }
        Event(db,actor,o,"orders.state."+next,new { before,after=next,o.Version });
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return Results.Ok(new { o.State,o.Version });
    }
    private static async Task<IResult> Incident(IncidentInput i, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        var reason=Text(i.Reason);if(reason.Length is < 1 or > 300)return Results.BadRequest();
        var id=Actor(actor);if(!await db.TransportOrders.AnyAsync(o=>o.Id==i.Id&&o.DriverId==id,ct))return Results.NotFound();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var o=await LockOrder(db,i.Id,ct);if(o is null||o.DriverId!=id)return Results.NotFound();
        var driver=await LockDriver(db,id,ct);if(driver is null||!driver.IsActive||!driver.User.IsActive)return Results.Forbid();
        if(o.Version!=i.Version||!DriverStates.Contains(o.State))return Conflict("El viaje cambió.");
        o.Version++;Event(db,actor,o,"orders.incident.reported",new { reason,state=o.State,o.Version });
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Results.Ok(new { o.State,o.Version });
    }
    private static async Task<IResult> Timeline(Guid id, ClaimsPrincipal actor, PortalDbContext db, CancellationToken ct)
    {
        var operations=actor.IsInRole(PortalRoles.Operations);var userId=Actor(actor);
        if(!await db.TransportOrders.AsNoTracking().AnyAsync(o=>o.Id==id&&(operations||db.Memberships.Any(m=>m.UserId==userId && m.CompanyId==o.CompanyId && m.IsActive && m.Company.IsActive)),ct))
            return Results.NotFound();
        var events = await db.WorkflowEvents.AsNoTracking()
            .Where(e => e.OrderId == id && (e.Action == "orders.created" || e.Action.StartsWith("orders.state.") ||
                e.Action == "orders.incident.reported" || e.Action == "orders.incident.resolved" || e.Action == "orders.schedule.changed"))
            .OrderByDescending(e => e.OccurredAt).ThenByDescending(e => e.Id).Take(100)
            .Select(e => new { e.Id, e.Action, e.OccurredAt, Snapshot = operations ? e.Snapshot : null }).ToListAsync(ct);
        var resolved = events.Where(e => e.Action == "orders.incident.resolved" && e.Snapshot != null)
            .Select(e => {
                using var doc = JsonDocument.Parse(e.Snapshot!);
                return doc.RootElement.GetProperty("incidentId").GetGuid();
            }).ToHashSet();
        return Results.Ok(events.AsEnumerable().Reverse().Select(e => new
        {
            state = e.Action switch {
                "orders.created" => "request_registered", "orders.incident.reported" => "incident",
                "orders.incident.resolved" => "incident_resolved", "orders.schedule.changed" => "rescheduled",
                _ => e.Action["orders.state.".Length..]
            },
            e.OccurredAt,
            note = IncidentNote(e.Snapshot),
            incidentId = operations && e.Action == "orders.incident.reported" && !resolved.Contains(e.Id) ? (Guid?)e.Id : null
        }));
    }
    private static string? IncidentNote(string? value)
    {
        if (value is null) return null;
        using var doc = JsonDocument.Parse(value);
        return doc.RootElement.TryGetProperty("reason", out var reason) ? reason.GetString() : null;
    }
}
