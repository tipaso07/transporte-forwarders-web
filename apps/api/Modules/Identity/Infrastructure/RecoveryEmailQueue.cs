using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using TransporteForwarders.Api.Infrastructure.Persistence;
using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Identity.Domain;

namespace TransporteForwarders.Api.Modules.Identity.Infrastructure;

internal sealed class RecoveryEmailQueue(IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("tf.password-recovery-delivery.v1");
    internal sealed record Message(string Recipient, string Link);

    internal void Enqueue(PasswordRecovery ticket, string recipient, string link)
    {
        var id = Guid.NewGuid();
        ticket.DeliveryId = id;
        ticket.DeliveryAfter = ticket.IssuedAt;
        ticket.DeliveryAttempts = 0;
        ticket.ProtectedDelivery = Protector(id).Protect(JsonSerializer.Serialize(new Message(recipient, link)));
    }

    internal Message Read(Guid id, string payload) =>
        JsonSerializer.Deserialize<Message>(Protector(id).Unprotect(payload)) ??
        throw new CryptographicException("Recovery email payload is invalid.");

    internal static void Clear(PasswordRecovery ticket)
    {
        ticket.DeliveryId = null;
        ticket.DeliveryAfter = null;
        ticket.DeliveryAttempts = 0;
        ticket.ProtectedDelivery = null;
    }

    private IDataProtector Protector(Guid id) => protector.CreateProtector(id.ToString("N"));
}

internal sealed class RecoveryEmailWorker(
    IServiceScopeFactory scopes, RecoveryDeliverySettings settings, RecoveryEmailQueue queue, ILogger<RecoveryEmailWorker> logger)
    : BackgroundService
{
    private const int MaxAttempts = 4;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.Preview && !settings.Live) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessOne(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                // Transport and database exceptions must not disclose the recipient, API key or reset URL.
                logger.LogWarning("Password recovery queue temporarily unavailable ({ErrorType}).", error.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task ProcessOne(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var now = DateTimeOffset.UtcNow;
        var ticket = await db.PasswordRecoveries.AsNoTracking()
            .Where(x => x.DeliveryId != null && x.DeliveryAfter <= now)
            .OrderBy(x => x.DeliveryAfter).ThenBy(x => x.UserId).FirstOrDefaultAsync(ct);
        if (ticket?.DeliveryId is not Guid id) return;

        // The lease and attempt number prevent two workers from claiming the same version.
        var current = db.PasswordRecoveries.Where(x => x.UserId == ticket.UserId && x.DeliveryId == id);
        var claim = current.Where(x => x.DeliveryAttempts == ticket.DeliveryAttempts && x.DeliveryAfter <= now);
        var attempt = ticket.DeliveryAttempts + 1;
        if (await claim.ExecuteUpdateAsync(set => set
            .SetProperty(x => x.DeliveryAfter, now.AddSeconds(45))
            .SetProperty(x => x.DeliveryAttempts, attempt), ct) != 1) return;

        var result = RecoveryDeliveryResult.Rejected;
        var eligible = attempt <= MaxAttempts && ticket.ProtectedDelivery is not null &&
            await current.AnyAsync(x => x.TokenHash != null && x.ExpiresAt > DateTimeOffset.UtcNow &&
                db.Users.Any(u => u.Id == x.UserId && u.IsActive && u.EmailConfirmed && u.SecurityStamp == x.SecurityStamp), ct);
        if (eligible)
        {
            try
            {
                var message = queue.Read(id, ticket.ProtectedDelivery!);
                if (settings.AllowsAddress(message.Recipient) && await db.Users.AnyAsync(u => u.Id == ticket.UserId &&
                    u.Email == message.Recipient && u.SecurityStamp == ticket.SecurityStamp, ct))
                    result = await scope.ServiceProvider.GetRequiredService<ResendRecoveryEmail>()
                        .SendAsync(id, message.Recipient, message.Link, ct);
            }
            catch (Exception error) when (error is CryptographicException or JsonException)
            {
                logger.LogWarning("Stored password recovery email could not be opened.");
            }
        }

        var claimed = current.Where(x => x.DeliveryAttempts == attempt);
        if (result == RecoveryDeliveryResult.Retry && attempt < MaxAttempts)
        {
            var next = DateTimeOffset.UtcNow.AddSeconds(15 * (1 << (attempt - 1)));
            await claimed.ExecuteUpdateAsync(set => set.SetProperty(x => x.DeliveryAfter, next), ct);
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await claimed.ExecuteUpdateAsync(set => set
            .SetProperty(x => x.DeliveryId, (Guid?)null)
            .SetProperty(x => x.DeliveryAfter, (DateTimeOffset?)null)
            .SetProperty(x => x.ProtectedDelivery, (string?)null), ct) == 1)
        {
            db.AuditEvents.Add(new AuditEvent
            {
                ResourceId = ticket.UserId,
                Action = result == RecoveryDeliveryResult.Accepted
                    ? settings.Preview ? "auth.password.email_preview" : "auth.password.email_accepted"
                    : "auth.password.email_discarded"
            });
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }
}
