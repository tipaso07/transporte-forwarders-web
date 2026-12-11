using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Identity.Presentation;

namespace TransporteForwarders.Api.Modules.Customers.Presentation;

public sealed record InviteInput(string Email, string Role);
public sealed record AcceptInviteInput(string Token, string Name, string Password, string? TurnstileToken);

public static class MembershipEndpoints
{
    public static IEndpointRouteBuilder MapMembershipEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/companies/{companyId:guid}").RequireAuthorization();
        group.MapGet("/members", ListMembers);
        group.MapPost("/invitations", Invite);
        routes.MapPost("/api/v1/auth/accept-invitation", Accept).AllowAnonymous().RequireRateLimiting("login");
        return routes;
    }
    private static Guid Actor(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static async Task<bool> CanManage(Guid companyId, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (user.IsInRole(PortalRoles.Administrator))
            return await db.Companies.AnyAsync(c => c.Id == companyId && c.IsActive, ct);
        var actor = Actor(user);
        return await db.Memberships.AnyAsync(m => m.CompanyId == companyId && m.UserId == actor && m.IsActive &&
            m.Company.IsActive && m.Role == PortalRoles.CustomerAdministrator, ct);
    }
    private static async Task<IResult> ListMembers(Guid companyId, ClaimsPrincipal user, PortalDbContext db, CancellationToken ct)
    {
        if (!await CanManage(companyId, user, db, ct)) return Results.NotFound();
        var result = await (from membership in db.Memberships.AsNoTracking()
                            join member in db.Users.AsNoTracking() on membership.UserId equals member.Id
                            where membership.CompanyId == companyId
                            orderby member.FullName, member.Id
                            select new { member.Id, member.FullName, member.Email, membership.Role,
                                Active = membership.IsActive && member.IsActive }).Take(100).ToListAsync(ct);
        return Results.Ok(result);
    }
    private static async Task<IResult> Invite(Guid companyId, InviteInput input, ClaimsPrincipal user,
        UserManager<PortalUser> users, PortalDbContext db, CancellationToken ct)
    {
        if (!await CanManage(companyId, user, db, ct)) return Results.NotFound();
        var email = input.Email?.Trim();
        if (email is null || email.Length > 254 || !MailAddress.TryCreate(email, out var parsed) ||
            parsed.Address != email || input.Role is not (PortalRoles.Customer or PortalRoles.CustomerAdministrator))
            return Results.BadRequest(new { message = "Correo o rol inválido." });
        if (await users.FindByEmailAsync(email) is not null)
            return Results.Conflict(new { message = "No se puede emitir esta invitación." });
        var normalized = users.NormalizeEmail(email)!;
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize invitation replacement for this company.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM tf.companies WHERE "Id" = {companyId} FOR UPDATE""", ct);
        // Recheck authorization after the lock.
        if (!await CanManage(companyId, user, db, ct)) return Results.NotFound();
        var now = DateTimeOffset.UtcNow;
        await db.Invitations.Where(x => x.CompanyId == companyId && x.NormalizedEmail == normalized &&
            x.AcceptedAt == null && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        var item = new CompanyInvitation
        {
            CompanyId = companyId, Email = email, NormalizedEmail = normalized, Role = input.Role,
            TokenHash = Hash(token), ExpiresAt = now.AddHours(24), InvitedBy = Actor(user)
        };
        db.Invitations.Add(item);
        db.AuditEvents.Add(new AuditEvent { ActorUserId = Actor(user), CompanyId = companyId, Action = "membership.invited", ResourceId = item.Id });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        // The raw token is returned once, never stored or logged. No mail is sent by this endpoint.
        return Results.Ok(new { item.Id, item.ExpiresAt, Token = token });
    }

    private static async Task<IResult> Accept(AcceptInviteInput input, UserManager<PortalUser> users,
        PortalDbContext db, TurnstileVerifier turnstile, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Token) || input.Token.Length != 43 || string.IsNullOrWhiteSpace(input.Name) ||
            input.Name.Length > 160 || string.IsNullOrWhiteSpace(input.Password) || input.Password.Length > 256)
            return Results.BadRequest(new { message = "Datos de activación inválidos." });
        if (!await turnstile.VerifyAsync(input.TurnstileToken, ct))
            return Results.BadRequest(new { message = "No se pudo verificar el acceso." });
        var hash = Hash(input.Token);
        var now = DateTimeOffset.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Claim the token atomically. A rollback releases it on failed user creation.
        var claimed = await db.Invitations.Where(x => x.TokenHash == hash && x.AcceptedAt == null &&
            x.RevokedAt == null && x.ExpiresAt > now && x.Company.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AcceptedAt, now), ct);
        if (claimed != 1) return InvalidInvite();
        var invite = await db.Invitations.AsNoTracking().SingleAsync(x => x.TokenHash == hash, ct);
        if (await users.FindByEmailAsync(invite.Email) is not null) return InvalidInvite();
        var member = new PortalUser
        {
            UserName = invite.Email, Email = invite.Email, FullName = input.Name.Trim(),
            EmailConfirmed = true, LockoutEnabled = true
        };
        var result = await users.CreateAsync(member, input.Password);
        if (!result.Succeeded) return Results.BadRequest(new { message = "No se pudo activar el acceso. Usa una contraseña de al menos 12 caracteres con mayúscula, minúscula, número y símbolo." });
        db.Memberships.Add(new CompanyMembership { CompanyId = invite.CompanyId, UserId = member.Id, Role = invite.Role });
        db.AuditEvents.Add(new AuditEvent { ActorUserId = member.Id, CompanyId = invite.CompanyId, Action = "membership.accepted", ResourceId = invite.Id });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static IResult InvalidInvite() => Results.BadRequest(new { message = "Invitación inválida o vencida." });
}