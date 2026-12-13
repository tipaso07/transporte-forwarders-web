using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.DataProtection;
using TransporteForwarders.Api.Infrastructure.Persistence;

namespace TransporteForwarders.Api.Modules.Identity.Infrastructure;

internal sealed class DevelopmentRecoveryMailbox
{
    private readonly string? origin;
    private readonly IDataProtector protector;

    internal bool Enabled => origin is not null;

    public DevelopmentRecoveryMailbox(IWebHostEnvironment environment, IConfiguration configuration,
        IDataProtectionProvider protection)
    {
        protector = protection.CreateProtector("tf.dev-password-recovery-mailbox.v1");
        if (!configuration.GetValue<bool>("PasswordRecovery:DevelopmentMailbox") ||
            !DevelopmentProvisioning.IsLocalDatabase(environment, configuration.GetConnectionString("Portal")))
            return;

        var configuredOrigin = configuration["Portal:Origin"] ?? "http://localhost:3001";
        if (!Uri.TryCreate(configuredOrigin, UriKind.Absolute, out var uri) ||
            uri.GetLeftPart(UriPartial.Authority) != configuredOrigin ||
            uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0 ||
            !(uri.IsLoopback || IsPrivateIpv4(uri.Host)))
            throw new InvalidOperationException("Password recovery preview requires a loopback or private IPv4 portal origin.");

        origin = configuredOrigin;
    }

    internal string Store(Guid userId, string token) =>
        protector.CreateProtector(userId.ToString("N")).Protect(origin + "/restablecer#token=" + token);

    internal string Read(Guid userId, string protectedLink) =>
        protector.CreateProtector(userId.ToString("N")).Unprotect(protectedLink);

    private static bool IsPrivateIpv4(string host)
    {
        if (!IPAddress.TryParse(host, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var bytes = ip.GetAddressBytes();
        return bytes[0] == 10 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
            || (bytes[0] == 192 && bytes[1] == 168);
    }
}
