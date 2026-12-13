using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Identity.Infrastructure;

namespace TransporteForwarders.Api.Modules.Identity.Presentation;

internal static class PasswordRecoveryEndpoints
{
    public sealed record RecoveryRequest(string? Email, string? TurnstileToken);
    public sealed record ResetRequest(string? Token, string? Password);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ReissueInterval = TimeSpan.FromMinutes(1);

    internal static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/forgot-password", Request).AllowAnonymous().RequireRateLimiting("password-recovery");
        group.MapPost("/reset-password", Reset).AllowAnonymous().RequireRateLimiting("password-recovery");
    }

    private static async Task<IResult> Request(RecoveryRequest input, UserManager<PortalUser> users, PortalDbContext db,
        DevelopmentRecoveryMailbox mailbox, RecoveryDeliverySettings settings, RecoveryEmailQueue queue,
        TurnstileVerifier turnstile, CancellationToken ct)
    {
        if (!settings.Enabled) return Results.NotFound();
        if (settings.Live && !await turnstile.VerifyRecoveryAsync(input.TurnstileToken, ct))
            return Results.BadRequest(new { message = "Completa la verificación y vuelve a intentar." });

        var started = Stopwatch.GetTimestamp();
        var email = input.Email?.Trim();
        if (settings.AllowsAddress(email))
            await Issue(email!, users, db, mailbox, settings, queue, ct);

        // Keep the same message and a response-time floor for known and unknown addresses.
        var remaining = TimeSpan.FromMilliseconds(350) - Stopwatch.GetElapsedTime(started);
        if (remaining > TimeSpan.Zero) await Task.Delay(remaining, ct);
        return Results.Accepted(value: new { message = "Si el correo está registrado, recibirás un enlace para restablecer tu contraseña." });
    }

    private static async Task Issue(string email, UserManager<PortalUser> users, PortalDbContext db,
        DevelopmentRecoveryMailbox mailbox, RecoveryDeliverySettings settings, RecoveryEmailQueue queue, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null) return;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockIdentityUserAsync(user.Id, ct);
        await db.Entry(user).ReloadAsync(ct);
        if (user.Email is null || !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase) ||
            !await Eligible(user, users, db, settings, ct)) return;

        var ticket = await db.PasswordRecoveries.FindAsync([user.Id], ct);
        var now = DateTimeOffset.UtcNow;
        if (ticket is not null && now - ticket.IssuedAt < ReissueInterval) return;
        if (ticket is null)
        {
            ticket = new PasswordRecovery { UserId = user.Id };
            db.PasswordRecoveries.Add(ticket);
        }

        var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        ticket.TokenHash = Digest(secret);
        ticket.SecurityStamp = user.SecurityStamp;
        ticket.ProtectedDevelopmentLink = settings.LocalMailbox ? mailbox.Store(user.Id, secret) : null;
        ticket.IssuedAt = now;
        ticket.ExpiresAt = now.Add(Lifetime);
        if (settings.Live || settings.Preview) queue.Enqueue(ticket, user.Email, settings.CreateLink(secret));
        else RecoveryEmailQueue.Clear(ticket);
        Audit(db, user.Id, "auth.password.recovery_requested");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task<IResult> Reset(ResetRequest input, UserManager<PortalUser> users, SignInManager<PortalUser> signIn,
        PortalDbContext db, RecoveryDeliverySettings settings, HttpContext http, CancellationToken ct)
    {
        if (!settings.Enabled) return Results.NotFound();
        if (input.Token is not { Length: 43 } || !input.Token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            return InvalidLink();

        var digest = Digest(input.Token);
        var owner = await db.PasswordRecoveries.AsNoTracking().Where(x => x.TokenHash == digest)
            .Select(x => (Guid?)x.UserId).SingleOrDefaultAsync(ct);
        if (owner is null) return InvalidLink();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockIdentityUserAsync(owner.Value, ct);
        var ticket = await db.PasswordRecoveries.FindAsync([owner.Value], ct);
        var user = await users.FindByIdAsync(owner.Value.ToString());
        if (user is null || ticket is null || ticket.TokenHash != digest ||
            ticket.ExpiresAt <= DateTimeOffset.UtcNow || ticket.SecurityStamp != user.SecurityStamp ||
            !await Eligible(user, users, db, settings, ct)) return InvalidLink();

        if (input.Password is not { Length: >= 12 and <= 256 })
            return Results.BadRequest(new { message = "Revisa los requisitos de la contraseña." });
        if (await users.CheckPasswordAsync(user, input.Password))
            return Results.BadRequest(new { message = "Usa una contraseña distinta de la anterior." });

        // The link is checked under the user lock. Identity applies its password policy and rotates the session stamp.
        var identityToken = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, identityToken, input.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.All(error => error.Code.StartsWith("Password", StringComparison.Ordinal)))
                return Results.BadRequest(new { message = "Revisa los requisitos de la contraseña." });
            return Results.StatusCode(503);
        }
        if (!(await users.ResetAccessFailedCountAsync(user)).Succeeded ||
            (user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow && !(await users.SetLockoutEndDateAsync(user, null)).Succeeded))
            return Results.StatusCode(503);

        ticket.TokenHash = null;
        ticket.SecurityStamp = null;
        ticket.ProtectedDevelopmentLink = null;
        RecoveryEmailQueue.Clear(ticket);
        Audit(db, user.Id, "auth.password.reset");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        // Do not log in during password recovery. Staff still complete MFA on their next login.
        await signIn.SignOutAsync();
        await http.SignOutAsync(StaffMfaEndpoints.Scheme);
        return Results.NoContent();
    }

    private static async Task<bool> Eligible(PortalUser user, UserManager<PortalUser> users, PortalDbContext db, RecoveryDeliverySettings settings, CancellationToken ct)
    {
        if (!user.IsActive || !user.EmailConfirmed || user.SecurityStamp is null ||
            !settings.AllowsAddress(user.Email))
            return false;

        var summary = await AuthEndpoints.GetSummary(user, users, db, ct);
        return summary.Roles.Length > 0 || summary.Companies.Length > 0;
    }

    private static string Digest(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(secret)));

    private static IResult InvalidLink() =>
        Results.BadRequest(new { code = "invalid_link", message = "El enlace venció o ya se utilizó. Solicita uno nuevo." });

    private static void Audit(PortalDbContext db, Guid userId, string action) =>
        db.AuditEvents.Add(new AuditEvent { ResourceId = userId, Action = action });
}
