namespace TransporteForwarders.Api.Modules.Quotes.Domain;

public sealed class SpotOpportunity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SourceOrderId { get; set; }
    public TransportOrder SourceOrder { get; set; } = null!;
    public string Destination { get; set; } = "";
    public DateOnly AvailableFrom { get; set; }
    public DateOnly AvailableUntil { get; set; }
    public DateOnly ExpiresOn { get; set; }
    public decimal MaxWeightKg { get; set; }
    public decimal MaxVolumeM3 { get; set; }
    public string State { get; set; } = "published";
    public Guid PublishedBy { get; set; }
    public DateTimeOffset PublishedAt { get; set; } = DateTimeOffset.UtcNow;
}
