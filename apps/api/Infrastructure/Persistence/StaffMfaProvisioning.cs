using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Identity.Presentation;

namespace TransporteForwarders.Api.Infrastructure.Persistence;

internal static class StaffMfaProvisioning
{
    internal static async Task IssueAsync(WebApplication app, string connection, bool replace)
    {
        DevelopmentProvisioning.RequireLocalDatabase(app, connection);
        var email = app.Configuration["StaffMfa:Email"]?.Trim();
        if (string.IsNullOrEmpty(email) || !email.EndsWith("@example.invalid", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set StaffMfa__Email to the address of a local test account.");

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<PortalUser>>();
        var user = await users.FindByEmailAsync(email);
        if (user is null) throw new InvalidOperationException("Development staff account not found.");

        await using var transaction = await db.Database.BeginTransactionAsync();
        await StaffMfaEndpoints.LockUser(db, user.Id, CancellationToken.None);
        await db.Entry(user).ReloadAsync();
        if (!user.IsActive || !user.EmailConfirmed || !StaffMfaEndpoints.IsStaff(await users.GetRolesAsync(user)))
            throw new InvalidOperationException("The local account must be active staff.");
        if (user.TwoFactorEnabled != replace)
            throw new InvalidOperationException(replace ? "The account has no authenticator to replace." :
                "Authenticator already active. Replacement requires the explicit --replace-staff-mfa command.");

        var state = await db.StaffAuthenticators.FindAsync(user.Id);
        if (state is null)
        {
            state = new StaffAuthenticator { UserId = user.Id };
            db.StaffAuthenticators.Add(state);
        }
        if (replace && !(await users.SetTwoFactorEnabledAsync(user, false)).Succeeded)
            throw new InvalidOperationException("Authenticator could not be reset.");
        if (!(await users.UpdateSecurityStampAsync(user)).Succeeded)
            throw new InvalidOperationException("Prior sessions could not be revoked.");

        var enrollment = StaffMfaEndpoints.Secret(18);
        state.EnrollmentHash = StaffMfaEndpoints.Hash(enrollment);
        state.EnrollmentExpiresAt = DateTimeOffset.UtcNow.AddMinutes(30);
        state.ProtectedKey = null;
        state.ChallengeHash = null;
        state.SetupChallengeHash = null;
        state.ChallengeExpiresAt = null;
        state.LastUsedStep = null;
        state.RecoveryHashes = [];
        StaffMfaEndpoints.Audit(db, user, replace ? "auth.mfa.dev_reset" : "auth.mfa.dev_invited");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine(enrollment);
    }
}
