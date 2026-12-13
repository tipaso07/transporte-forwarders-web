using Microsoft.AspNetCore.Identity;
using TransporteForwarders.Api.Modules.Identity.Domain;
using TransporteForwarders.Api.Modules.Identity.Infrastructure;

namespace TransporteForwarders.Api.Infrastructure.Persistence;

internal static class RecoveryMailboxReader
{
    internal static async Task ReadAsync(WebApplication app, string connection)
    {
        DevelopmentProvisioning.RequireLocalDatabase(app, connection);
        var email = app.Configuration["PasswordRecovery:Email"]?.Trim();
        if (email is null || !email.EndsWith("@example.invalid", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set PasswordRecovery__Email to a fictional local account.");

        await using var scope = app.Services.CreateAsyncScope();
        var mailbox = scope.ServiceProvider.GetRequiredService<DevelopmentRecoveryMailbox>();
        if (!mailbox.Enabled) throw new InvalidOperationException("Enable the local development mailbox.");
        var users = scope.ServiceProvider.GetRequiredService<UserManager<PortalUser>>();
        var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var user = await users.FindByEmailAsync(email);
        var ticket = user is null ? null : await db.PasswordRecoveries.FindAsync(user.Id);
        if (user is null || !user.IsActive || !user.EmailConfirmed || ticket?.ProtectedDevelopmentLink is null ||
            ticket.ExpiresAt <= DateTimeOffset.UtcNow || ticket.SecurityStamp != user.SecurityStamp)
            throw new InvalidOperationException("No valid recovery link for this local account.");

        Console.WriteLine(mailbox.Read(user.Id, ticket.ProtectedDevelopmentLink));
    }
}
