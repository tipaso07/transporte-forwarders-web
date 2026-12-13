namespace TransporteForwarders.Api.Modules.Identity.Domain;

public sealed class PasswordRecovery
{
    public Guid UserId { get; set; }
    public string? TokenHash { get; set; }
    public string? SecurityStamp { get; set; }
    public string? ProtectedDevelopmentLink { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
