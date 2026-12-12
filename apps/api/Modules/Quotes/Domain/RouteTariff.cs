using TransporteForwarders.Api.Modules.Fleet.Domain;

namespace TransporteForwarders.Api.Modules.Quotes.Domain;

public sealed class RouteTariff
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Origin { get; set; } = "";
    public string Destination { get; set; } = "";
    public Guid VehicleTypeId { get; set; }
    public VehicleType VehicleType { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "PEN";
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidUntil { get; set; }
    public string Conditions { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
