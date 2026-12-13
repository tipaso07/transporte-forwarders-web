namespace TransporteForwarders.Api.Modules.Fleet.Domain;

public sealed class ComplianceDocument
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? VehicleId { get; init; }
    public Guid? DriverId { get; init; }
    public required string Kind { get; init; }
    public required string DocumentNumber { get; init; }
    public string? LicenseCategory { get; init; }
    public DateOnly ExpiresOn { get; init; }
    public bool IsCurrent { get; set; } = true;
    public Guid RecordedBy { get; init; }
    public DateTimeOffset RecordedAt { get; init; } = DateTimeOffset.UtcNow;
}
