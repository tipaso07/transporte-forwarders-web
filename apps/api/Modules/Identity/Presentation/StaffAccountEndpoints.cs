using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;

namespace TransporteForwarders.Api.Modules.Identity.Presentation;

internal static class StaffAccountEndpoints
{
    private const int PageSize = 50;

    internal static void Map(RouteGroupBuilder auth)
    {
        var staff = auth.MapGroup("/staff-accounts")
            .RequireAuthorization("Administrator")
            .RequireAuthorization(policy => policy.RequireClaim(StaffMfaEndpoints.MethodClaim, StaffMfaEndpoints.Method));
        staff.MapGet("/", List);
        staff.MapPost("/{id:guid}/deactivate", Deactivate).RequireRateLimiting("quote");
    }

    private static IQueryable<Guid> AccountsInRole(PortalDbContext db, string role) =>
        from member in db.UserRoles
        join assignedRole in db.Roles on member.RoleId equals assignedRole.Id
        where assignedRole.Name == role
        select member.UserId;

    private static async Task<IResult> List(PortalDbContext db, int? page, CancellationToken ct)
    {
        var administrators = AccountsInRole(db, PortalRoles.Administrator);
        var operations = AccountsInRole(db, PortalRoles.Operations);
        var offset = (Math.Clamp(page ?? 1, 1, 10000) - 1) * PageSize;
        var rows = await db.Users.AsNoTracking()
            .Where(user => administrators.Contains(user.Id) || operations.Contains(user.Id))
            .OrderByDescending(user => user.IsActive)
            .ThenBy(user => user.FullName)
            .ThenBy(user => user.Id)
            .Skip(offset).Take(PageSize + 1)
            .Select(user => new
            {
                user.Id, Name = user.FullName, user.Email, user.IsActive,
                Administrator = administrators.Contains(user.Id),
                Operations = operations.Contains(user.Id)
            })
            .ToListAsync(ct);
        return Results.Ok(new { items = rows.Take(PageSize), hasMore = rows.Count > PageSize });
    }

    private static async Task<IResult> Deactivate(Guid id, ClaimsPrincipal principal,
        PortalDbContext db, UserManager<PortalUser> users, CancellationToken ct)
    {
        var actorId = Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (actorId == id)
            return Results.Conflict(new { message = "Otro administrador debe dar de baja tu cuenta." });

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serialize reciprocal requests and recheck the actor after taking both locks.
        foreach (var userId in new[] { actorId, id }.Order())
            await db.LockIdentityUserAsync(userId, ct);

        var administrators = AccountsInRole(db, PortalRoles.Administrator);
        var actorStamp = principal.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType);
        if (actorStamp is null || !await db.Users.AnyAsync(user => user.Id == actorId && user.IsActive &&
                user.SecurityStamp == actorStamp &&
                user.EmailConfirmed && user.TwoFactorEnabled && administrators.Contains(user.Id), ct))
            return Results.Forbid();

        var operations = AccountsInRole(db, PortalRoles.Operations);
        var target = await db.Users.SingleOrDefaultAsync(user => user.Id == id &&
            (administrators.Contains(user.Id) || operations.Contains(user.Id)), ct);
        if (target is null) return Results.NotFound();
        if (!target.IsActive) return Results.NoContent();

        target.IsActive = false;
        target.TwoFactorEnabled = false;
        if (!(await users.UpdateSecurityStampAsync(target)).Succeeded)
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable);

        var authenticator = await db.StaffAuthenticators.FindAsync([id], ct);
        if (authenticator is not null) db.StaffAuthenticators.Remove(authenticator);
        db.AuditEvents.Add(new AuditEvent { ActorUserId = actorId, ResourceId = id, Action = "staff.deactivated" });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Results.NoContent();
    }
}
