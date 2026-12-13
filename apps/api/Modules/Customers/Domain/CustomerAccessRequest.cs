namespace TransporteForwarders.Api.Modules.Customers.Domain;

public sealed class CustomerAccessRequest
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string LegalName { get; init; }
    public required string CountryCode { get; init; }
    public required string TaxId { get; init; }
    public required string ContactName { get; init; }
    public required string Email { get; init; }
    public required string Phone { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public Guid? CompanyId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
}
