using TransporteForwarders.Api.Modules.Customers.Domain;
using TransporteForwarders.Api.Modules.Fleet.Domain;
using TransporteForwarders.Api.Modules.Drivers.Domain;

namespace TransporteForwarders.Api.Modules.Quotes.Domain;

public sealed class QuoteRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid CreatedBy { get; set; }
    public Guid ClientRequestId { get; set; }
    public string Origin { get; set; } = "";
    public string Destination { get; set; } = "";
    public DateOnly PickupDate { get; set; }
    public DateOnly DeliveryDate { get; set; }
    public decimal WeightKg { get; set; }
    public decimal VolumeM3 { get; set; }
    public string Description { get; set; } = "";
    public string ClientReference { get; set; } = "";
    public Guid? TariffId { get; set; }
    public Guid? SpotOpportunityId { get; set; }
    public Guid? VehicleTypeId { get; set; }
    public VehicleType? VehicleType { get; set; }
    public decimal? Amount { get; set; }
    public string? Currency { get; set; }
    public string Conditions { get; set; } = "";
    public DateOnly? OfferValidUntil { get; set; }
    public string State { get; set; } = "pending";
    public string ReviewNote { get; set; } = "";
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public TransportOrder? Order { get; set; }
}

public sealed class TransportOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public long Number { get; set; }
    public Guid QuoteId { get; set; }
    public QuoteRequest Quote { get; set; } = null!;
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
    public Guid VehicleBlockId { get; set; }
    public Guid? DriverId { get; set; }
    public DriverAccount? Driver { get; set; }
    public string Model { get; set; } = "";
    public string Origin { get; set; } = "";
    public string Destination { get; set; } = "";
    public DateOnly PickupDate { get; set; }
    public DateOnly DeliveryDate { get; set; }
    public decimal WeightKg { get; set; }
    public decimal VolumeM3 { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "";
    public string Conditions { get; set; } = "";
    public string Description { get; set; } = "";
    public string ClientReference { get; set; } = "";
    public string PurchaseOrder { get; set; } = "";
    public string GuideReference { get; set; } = "";
    public string Sender { get; set; } = "";
    public string PickupAddress { get; set; } = "";
    public string Recipient { get; set; } = "";
    public string DeliveryAddress { get; set; } = "";
    public int? PackagesCount { get; set; }
    public string State { get; set; } = "request_registered";
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WorkflowEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuoteId { get; set; }
    public Guid? OrderId { get; set; }
    public Guid ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string Snapshot { get; set; } = "{}";
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}
