using Microsoft.AspNetCore.DataProtection;

namespace TransporteForwarders.Api.Modules.Identity.Infrastructure;

internal sealed class DevelopmentRecoveryMailbox(RecoveryDeliverySettings settings, IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("tf.dev-password-recovery-mailbox.v1");
    internal bool Enabled => settings.LocalMailbox;

    internal string Store(Guid userId, string token) =>
        protector.CreateProtector(userId.ToString("N")).Protect(settings.CreateLink(token));

    internal string Read(Guid userId, string protectedLink) =>
        protector.CreateProtector(userId.ToString("N")).Unprotect(protectedLink);
}
