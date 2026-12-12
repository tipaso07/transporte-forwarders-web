using TransporteForwarders.Api.Modules.Quotes.Domain;

namespace TransporteForwarders.Api.Modules.Tracking.Domain;

public sealed class OrderTrackingCredential
{
    public Guid OrderId { get; set; }
    public TransportOrder Order { get; set; } = null!;
    public byte[] SecretHash { get; set; } = [];
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public int Version { get; set; }
}
