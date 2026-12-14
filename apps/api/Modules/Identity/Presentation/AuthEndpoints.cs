using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;

namespace TransporteForwarders.Api.Modules.Identity.Presentation;

public sealed record PasswordChangeRequest(string CurrentPassword, string NewPassword);
public sealed record LoginRequest(string Email, string Password, string? TurnstileToken);
public sealed record MembershipSummary(Guid Id, string Name, string Role);
public sealed record SessionSummary(Guid Id, string Name, string Email, string[] Roles, MembershipSummary[] Companies);

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/auth").WithTags("Authentication");
        group.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting("login");
        group.MapPost("/logout", Logout).RequireAuthorization();
        group.MapPost("/change-password", ChangePassword).RequireAuthorization().RequireRateLimiting("login");
        group.MapGet("/me", Me).RequireAuthorization();
        StaffMfaEndpoints.Map(group);
        StaffAccountEndpoints.Map(group);
        PasswordRecoveryEndpoints.Map(group);
        return routes;
    }

    private static async Task<IResult> Login(LoginRequest input, UserManager<PortalUser> users,
        SignInManager<PortalUser> signIn, PortalDbContext db, TurnstileVerifier turnstile, HttpContext http,
        IWebHostEnvironment environment, IConfiguration configuration, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Email) || input.Email.Length > 254 ||
            string.IsNullOrEmpty(input.Password) || input.Password.Length > 256)
            return Results.BadRequest(new { message = "Revisa los datos de acceso." });
        if (!await turnstile.VerifyAsync(input.TurnstileToken, ct))
            return Results.BadRequest(new { message = "No se pudo verificar el acceso." });

        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is null)
        {
            // Perform a comparable hash verification for unknown accounts.
            users.PasswordHasher.VerifyHashedPassword(new PortalUser(), DummyHash.Value, input.Password);
            return InvalidCredentials();
        }
        if (!user.IsActive || !user.EmailConfirmed)
        {
            users.PasswordHasher.VerifyHashedPassword(user, DummyHash.Value, input.Password);
            return InvalidCredentials();
        }
        var result = await signIn.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true);
        // Do not disclose account existence, lockout or confirmation status.
        if (!result.Succeeded)
            return InvalidCredentials();
        var summary = await GetSummary(user, users, db, ct);
        if (summary.Roles.Length == 0 && summary.Companies.Length == 0)
            return InvalidCredentials();
        var staff = StaffMfaEndpoints.IsStaff(summary.Roles);
        if (staff && (user.TwoFactorEnabled || StaffMfaEndpoints.Required(environment, configuration)))
            return await StaffMfaEndpoints.Begin(http, user, db, ct);
        if (user.TwoFactorEnabled) return InvalidCredentials();
        await http.SignOutAsync(StaffMfaEndpoints.Scheme);
        // Audit before issuing the session cookie.
        db.AuditEvents.Add(new AuditEvent { ActorUserId = user.Id, Action = "auth.login", ResourceId = user.Id });
        await db.SaveChangesAsync(ct);
        await signIn.SignInAsync(user, isPersistent: false);
        return Results.Ok(summary);
    }
    internal static IResult InvalidCredentials() =>
        Results.Json(new { message = "Usuario o contraseña incorrectos." }, statusCode: 401);

    private static async Task<IResult> Me(HttpContext http, UserManager<PortalUser> users, PortalDbContext db, CancellationToken ct)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null || !user.IsActive || !user.EmailConfirmed) return Results.Unauthorized();
        var summary = await GetSummary(user, users, db, ct);
        return summary.Roles.Length == 0 && summary.Companies.Length == 0
            ? Results.Forbid() : Results.Ok(summary);
    }

    private static async Task<IResult> Logout(HttpContext http, UserManager<PortalUser> users,
        SignInManager<PortalUser> signIn, PortalDbContext db, CancellationToken ct)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is not null)
        {
            // Invalidate replay of previously issued cookies, including other sessions.
            var result = await users.UpdateSecurityStampAsync(user);
            if (!result.Succeeded) return Results.Problem(statusCode: 503);
            db.AuditEvents.Add(new AuditEvent { ActorUserId = user.Id, Action = "auth.logout", ResourceId = user.Id });
            await db.SaveChangesAsync(ct);
        }
        await signIn.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> ChangePassword(PasswordChangeRequest input, HttpContext http, UserManager<PortalUser> users, SignInManager<PortalUser> signIn, PortalDbContext db, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(input.CurrentPassword) || input.CurrentPassword.Length > 256 ||
            string.IsNullOrEmpty(input.NewPassword) || input.NewPassword.Length is < 12 or > 256 || input.CurrentPassword == input.NewPassword)
            return Results.BadRequest();
        var user = await users.GetUserAsync(http.User);
        if (user is null || !user.IsActive || !user.EmailConfirmed) return Results.Unauthorized();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await users.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded) return Results.BadRequest();
        db.AuditEvents.Add(new AuditEvent { ActorUserId = user.Id, Action = "auth.password.changed", ResourceId = user.Id });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await signIn.SignOutAsync();
        return Results.NoContent();
    }
    internal static async Task<SessionSummary> GetSummary(PortalUser user, UserManager<PortalUser> users, PortalDbContext db, CancellationToken ct)
    {
        var companies = await db.Memberships.AsNoTracking()
            .Where(x => x.UserId == user.Id && x.IsActive && x.Company.IsActive)
            .OrderBy(x => x.Company.LegalName)
            .Select(x => new MembershipSummary(x.CompanyId, x.Company.LegalName, x.Role)).ToArrayAsync(ct);
        var assignedRoles = await users.GetRolesAsync(user);
        var activeDriver = assignedRoles.Contains(PortalRoles.Driver) && await db.Drivers.AnyAsync(d => d.UserId == user.Id && d.IsActive, ct);
        var roles = assignedRoles
            .Where(r => r is PortalRoles.Operations or PortalRoles.Administrator || (r == PortalRoles.Driver && activeDriver)).ToArray();
        return new SessionSummary(user.Id, user.FullName, user.Email!, roles, companies);
    }

    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordHasher<PortalUser>().HashPassword(new PortalUser(), Guid.NewGuid().ToString()));
}