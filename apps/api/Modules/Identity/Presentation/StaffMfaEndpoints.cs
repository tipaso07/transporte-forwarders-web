using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Net.Codecrete.QrCodeGenerator;
using OtpNet;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;

namespace TransporteForwarders.Api.Modules.Identity.Presentation;

internal static class StaffMfaEndpoints
{
    internal const string Scheme = "StaffMfaPending";
    internal const string MethodClaim = "amr";
    internal const string Method = "mfa";
    internal static readonly object RateIdentityKey = new();
    internal static string CookieName(bool development) => development ? "tf.mfa.dev" : "__Host-tf.mfa";
    private const string ChallengeClaim = "mfa_challenge";
    private const string StampClaim = "mfa_stamp";
    private const string Issuer = "Transporte Forwarders";
    private const int RecoveryLength = 20;
    private static readonly VerificationWindow Window = new(previous: 1, future: 1);

    public sealed record EnrollmentInput(string? Code);
    public sealed record VerificationInput(string? Code, bool Recovery);

    internal static bool IsStaff(IEnumerable<string> roles) =>
        roles.Contains(PortalRoles.Administrator) || roles.Contains(PortalRoles.Operations);

    internal static bool Required(IWebHostEnvironment env, IConfiguration configuration) =>
        !env.IsDevelopment() || configuration.GetValue<bool>("Portal:RequireStaffMfa");

    internal static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/mfa-enroll", Enroll).AllowAnonymous().RequireRateLimiting("mfa");
        group.MapPost("/mfa-verify", Verify).AllowAnonymous().RequireRateLimiting("mfa");
        group.MapPost("/mfa-cancel", Cancel).AllowAnonymous();
    }

    private static async Task<IResult> Cancel(HttpContext http, UserManager<PortalUser> users, PortalDbContext db, CancellationToken ct)
    {
        var ticket = await http.AuthenticateAsync(Scheme);
        if (ticket.Principal is not null)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var session = await LoadChallenge(http, users, db, ct);
            if (session is { } active)
            {
                active.State.ChallengeHash = null;
                active.State.SetupChallengeHash = null;
                active.State.ChallengeExpiresAt = null;
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
        }
        await http.SignOutAsync(Scheme);
        return Results.NoContent();
    }

    internal static async Task<IResult> Begin(HttpContext http, PortalUser user, PortalDbContext db, CancellationToken ct)
    {
        var stamp = user.SecurityStamp;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockUser(db, user.Id, ct);
        await db.Entry(user).ReloadAsync(ct);
        if (user.SecurityStamp != stamp || !user.IsActive || !user.EmailConfirmed ||
            user.LockoutEnd > DateTimeOffset.UtcNow) return AuthEndpoints.InvalidCredentials();

        var state = await db.StaffAuthenticators.FindAsync([user.Id], ct);
        if (state is null)
        {
            state = new StaffAuthenticator { UserId = user.Id };
            db.StaffAuthenticators.Add(state);
        }
        var challenge = Secret(24);
        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        state.ChallengeHash = Hash(challenge);
        state.ChallengeExpiresAt = expires;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        // Successful password validation alone never grants staff access.
        await http.SignOutAsync(IdentityConstants.ApplicationScheme);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ChallengeClaim, challenge),
            new Claim(StampClaim, user.SecurityStamp!)
        ], Scheme));
        await http.SignInAsync(Scheme, principal, new AuthenticationProperties { ExpiresUtc = expires });
        return Results.Json(new { next = user.TwoFactorEnabled ? "verify" : "enroll" }, statusCode: 202);
    }

    private static async Task<IResult> Enroll(EnrollmentInput input, HttpContext http,
        UserManager<PortalUser> users, PortalDbContext db, IDataProtectionProvider protection, CancellationToken ct)
    {
        var code = input.Code?.Trim();
        if (code is not { Length: 24 }) return InvalidCode();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var session = await LoadChallenge(http, users, db, ct);
        if (session is null) return Expired();
        var (user, state) = session.Value;
        if (user.TwoFactorEnabled) return Expired();
        if (state.EnrollmentExpiresAt is null || state.EnrollmentExpiresAt <= DateTimeOffset.UtcNow || !Matches(code, state.EnrollmentHash))
        {
            await RecordFailure(users, user, db, transaction, ct);
            return InvalidCode();
        }

        var setupKey = Base32Encoding.ToString(RandomNumberGenerator.GetBytes(20)).TrimEnd('=');
        var path = Uri.EscapeDataString(Issuer) + ":" + Uri.EscapeDataString(user.Email!);
        var uri = $"otpauth://totp/{path}?secret={setupKey}&issuer={Uri.EscapeDataString(Issuer)}&digits=6&period=30";
        var qr = QrCode.EncodeText(uri, QrCode.Ecc.Medium).ToSvgString(4);
        state.ProtectedKey = Protector(protection, user.Id).Protect(setupKey);
        state.SetupChallengeHash = state.ChallengeHash;
        state.EnrollmentHash = null;
        state.EnrollmentExpiresAt = null;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Results.Ok(new { setupKey, qrImage = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(qr)) });
    }

    private static async Task<IResult> Verify(VerificationInput input, HttpContext http,
        UserManager<PortalUser> users, SignInManager<PortalUser> signIn, PortalDbContext db,
        IDataProtectionProvider protection, CancellationToken ct)
    {
        if (input.Code is not { Length: > 0 and <= 40 }) return InvalidCode();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var session = await LoadChallenge(http, users, db, ct);
        if (session is null) return Expired();
        var (user, state) = session.Value;
        var enrolling = !user.TwoFactorEnabled;
        // Only the current challenge that redeemed an enrollment code can confirm setup.
        if (state.ProtectedKey is null || (enrolling && state.SetupChallengeHash != state.ChallengeHash))
            return InvalidCode();

        var proof = input.Code.Trim();
        var valid = input.Recovery
            ? !enrolling && RedeemRecovery(state, proof)
            : RedeemTotp(state, proof, protection);
        if (!valid)
        {
            await RecordFailure(users, user, db, transaction, ct);
            return InvalidCode();
        }

        string[]? recoveryCodes = null;
        if (enrolling)
        {
            if (!(await users.SetTwoFactorEnabledAsync(user, true)).Succeeded) return Results.StatusCode(503);
            recoveryCodes = Enumerable.Range(0, 10).Select(_ => FormatRecovery(Convert.ToHexString(RandomNumberGenerator.GetBytes(10)))).ToArray();
            state.RecoveryHashes = recoveryCodes.Select(code => Hash(NormalizeRecovery(code))).ToArray();
            Audit(db, user, "auth.mfa.enrolled");
        }
        if (!(await users.ResetAccessFailedCountAsync(user)).Succeeded) return Results.StatusCode(503);
        state.ChallengeHash = null;
        state.SetupChallengeHash = null;
        state.ChallengeExpiresAt = null;
        Audit(db, user, input.Recovery ? "auth.mfa.recovery_used" : "auth.login.mfa");
        var summary = await AuthEndpoints.GetSummary(user, users, db, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await http.SignOutAsync(Scheme);
        await signIn.SignInWithClaimsAsync(user, isPersistent: false, [new Claim(MethodClaim, Method)]);
        return Results.Ok(new { session = summary, recoveryCodes, recoveryRemaining = state.RecoveryHashes.Length });
    }

    private static async Task<(PortalUser User, StaffAuthenticator State)?> LoadChallenge(HttpContext http,
        UserManager<PortalUser> users, PortalDbContext db, CancellationToken ct)
    {
        var ticket = await http.AuthenticateAsync(Scheme);
        var principal = ticket.Principal;
        if (principal is null || !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return null;

        await LockUser(db, userId, ct);
        var user = await users.FindByIdAsync(userId.ToString());
        var state = await db.StaffAuthenticators.FindAsync([userId], ct);
        var challenge = principal.FindFirstValue(ChallengeClaim);
        if (user is null || state is null || challenge is null || !user.IsActive || !user.EmailConfirmed ||
            principal.FindFirstValue(StampClaim) != user.SecurityStamp || user.LockoutEnd > DateTimeOffset.UtcNow ||
            state.ChallengeExpiresAt is null || state.ChallengeExpiresAt <= DateTimeOffset.UtcNow ||
            !Matches(challenge, state.ChallengeHash) || !IsStaff(await users.GetRolesAsync(user)))
            return null;
        return (user, state);
    }

    private static bool RedeemTotp(StaffAuthenticator state, string code, IDataProtectionProvider protection)
    {
        if (code.Length != 6 || !code.All(char.IsAsciiDigit)) return false;
        var secret = Protector(protection, state.UserId).Unprotect(state.ProtectedKey!);
        var provider = new Totp(Base32Encoding.ToBytes(secret));
        if (!provider.VerifyTotp(code, out long step, Window) || state.LastUsedStep >= step) return false;
        state.LastUsedStep = step;
        return true;
    }

    private static bool RedeemRecovery(StaffAuthenticator state, string code)
    {
        var normalized = NormalizeRecovery(code);
        if (normalized.Length != RecoveryLength || !normalized.All(Uri.IsHexDigit)) return false;
        var index = Array.FindIndex(state.RecoveryHashes, hash => Matches(normalized, hash));
        if (index < 0) return false;
        state.RecoveryHashes = state.RecoveryHashes.Where((_, position) => position != index).ToArray();
        return true;
    }

    private static async Task RecordFailure(UserManager<PortalUser> users, PortalUser user,
        PortalDbContext db, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, CancellationToken ct)
    {
        if (!(await users.AccessFailedAsync(user)).Succeeded) throw new InvalidOperationException("Could not record authentication failure.");
        Audit(db, user, "auth.mfa.failed");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    internal static Task LockUser(PortalDbContext db, Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM tf.identity_users WHERE "Id" = {id} FOR UPDATE""", ct);

    internal static void Audit(PortalDbContext db, PortalUser user, string action) =>
        db.AuditEvents.Add(new AuditEvent { ActorUserId = user.Id, ResourceId = user.Id, Action = action });

    internal static string Secret(int bytes) => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(bytes));
    internal static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static bool Matches(string value, string? expected) => expected is not null &&
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(value)), Encoding.ASCII.GetBytes(expected));

    private static string FormatRecovery(string code) => string.Join('-', Enumerable.Range(0, 4).Select(i => code.Substring(i * 5, 5)));
    private static string NormalizeRecovery(string code) => code.Replace("-", "").ToUpperInvariant();
    private static IDataProtector Protector(IDataProtectionProvider provider, Guid id) =>
        provider.CreateProtector("tf.staff-authenticator.v1", id.ToString("N"));

    private static IResult InvalidCode() =>
        Results.Json(new { message = "El código no es válido o ya se utilizó." }, statusCode: 401);
    private static IResult Expired() =>
        Results.Json(new { message = "La verificación venció. Vuelve a iniciar sesión.", expired = true }, statusCode: 401);
}
