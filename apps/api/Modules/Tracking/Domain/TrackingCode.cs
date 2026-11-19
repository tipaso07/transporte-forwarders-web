namespace TransporteForwarders.Api.Modules.Tracking.Domain;

public sealed record TrackingCode
{
    private TrackingCode(string value) => Value = value;

    public string Value { get; }

    public static TrackingCode Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("El código de seguimiento es obligatorio.", nameof(value));
        }

        return new TrackingCode(value.Trim().ToUpperInvariant());
    }
}
