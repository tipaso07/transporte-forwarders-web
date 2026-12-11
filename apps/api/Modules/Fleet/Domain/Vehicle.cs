namespace TransporteForwarders.Api.Modules.Fleet.Domain;

public sealed class VehicleType
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public decimal MaxWeightKg { get; set; }
    public decimal MaxVolumeM3 { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Vehicle
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TypeId { get; set; }
    public VehicleType Type { get; set; } = null!;
    public string Plate { get; set; } = "";
    public string State { get; set; } = "available";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset RegisteredAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class VehicleBlock
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string Kind { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public Guid CreatedBy { get; set; }
}