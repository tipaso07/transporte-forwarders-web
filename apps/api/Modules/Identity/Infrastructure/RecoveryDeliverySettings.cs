using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using TransporteForwarders.Api.Infrastructure.Persistence;

namespace TransporteForwarders.Api.Modules.Identity.Infrastructure;

internal sealed class RecoveryDeliverySettings
{
    private readonly string? origin;
    internal bool LocalMailbox { get; }
    internal bool Preview { get; }
    internal bool Live { get; }
    internal bool Enabled => LocalMailbox || Live;
    internal string? From { get; }
    internal string? ApiKey { get; }

    public RecoveryDeliverySettings(IWebHostEnvironment environment, IConfiguration configuration)
    {
        LocalMailbox = configuration.GetValue<bool>("PasswordRecovery:DevelopmentMailbox") &&
            DevelopmentProvisioning.IsLocalDatabase(environment, configuration.GetConnectionString("Portal"));
        Preview = LocalMailbox && configuration.GetValue<bool>("PasswordRecovery:ResendPreview");
        Live = !environment.IsDevelopment() && configuration.GetValue<bool>("PasswordRecovery:ResendEnabled");
        if (!Enabled) return;

        var configuredOrigin = configuration["Portal:Origin"] ?? (LocalMailbox ? "http://localhost:3001" : null);
        if (!Uri.TryCreate(configuredOrigin, UriKind.Absolute, out var uri) ||
            uri.GetLeftPart(UriPartial.Authority) != configuredOrigin || uri.UserInfo.Length > 0 ||
            (Live ? uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback || IsPrivateIpv4(uri.Host) :
                uri.Scheme is not ("http" or "https") || !(uri.IsLoopback || IsPrivateIpv4(uri.Host))))
            throw new InvalidOperationException("Configure a trusted Portal:Origin for password recovery.");

        origin = configuredOrigin;
        if (Preview)
        {
            From = "Transporte Forwarders <no-responder@example.invalid>";
            ApiKey = "re_local_preview";
        }
        else if (Live)
        {
            From = configuration["PasswordRecovery:ResendFrom"];
            ApiKey = configuration["PasswordRecovery:ResendApiKey"];
            if (!MailAddress.TryCreate(From, out var sender) || sender.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) ||
                ApiKey is not { Length: > 10 } || !ApiKey.StartsWith("re_", StringComparison.Ordinal) || ApiKey.Any(char.IsWhiteSpace))
                throw new InvalidOperationException("Configure a verified Resend sender and server-side API key.");
        }
    }

    internal bool AllowsAddress(string? email) =>
        email is { Length: > 0 and <= 254 } &&
        (LocalMailbox ? email.EndsWith("@example.invalid", StringComparison.OrdinalIgnoreCase) :
            MailAddress.TryCreate(email, out var parsed) && string.Equals(parsed.Address, email, StringComparison.Ordinal));

    internal string CreateLink(string token) => origin + "/restablecer#token=" + token;

    private static bool IsPrivateIpv4(string host)
    {
        if (!IPAddress.TryParse(host, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var bytes = ip.GetAddressBytes();
        return bytes[0] == 10 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
            || (bytes[0] == 192 && bytes[1] == 168);
    }
}
