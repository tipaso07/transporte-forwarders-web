using TransporteForwarders.Api.Modules.Quotes.Domain;

namespace TransporteForwarders.Api.Modules.OrderRecords.Domain;

public sealed class OrderChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public TransportOrder Order { get; set; } = null!;
    public Guid RequestedBy { get; set; }
    public Guid RequestKey { get; set; }
    public string Field { get; set; } = "";
    public string OriginalValue { get; set; } = "";
    public string ProposedValue { get; set; } = "";
    public string State { get; set; } = "pending";
    public int Version { get; set; } = 1;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<OrderChangeEvent> Events { get; set; } = [];
}

public sealed class OrderChangeEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChangeId { get; set; }
    public Guid ActorId { get; set; }
    public int Version { get; set; }
    public string Action { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class OrderDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public TransportOrder Order { get; set; } = null!;
    public Guid UploadedBy { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string Category { get; set; } = "";
    public string Visibility { get; set; } = "";
    public string State { get; set; } = "uploading";
    public string Sha256 { get; set; } = "";
    public int SizeBytes { get; set; }
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
