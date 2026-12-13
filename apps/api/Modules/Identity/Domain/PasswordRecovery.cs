namespace TransporteForwarders.Api.Modules.Identity.Domain;

public sealed class PasswordRecovery
{
    public Guid UserId { get; set; }
    public string? TokenHash { get; set; }
    public string? SecurityStamp { get; set; }
    public string? ProtectedDevelopmentLink { get; set; }
    public Guid? DeliveryId { get; set; }
    public DateTimeOffset? DeliveryAfter { get; set; }
    public int DeliveryAttempts { get; set; }
    public string? ProtectedDelivery { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
