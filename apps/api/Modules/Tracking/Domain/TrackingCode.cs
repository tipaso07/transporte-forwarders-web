using System.Globalization;

namespace TransporteForwarders.Api.Modules.Tracking.Domain;

public static class TrackingCode
{
    public static bool TryParse(string? value, out long number)
    {
        number = 0;
        var code = value.AsSpan().Trim();
        if (code.Length is < 9 or > 22 || !code.StartsWith("TF-", StringComparison.OrdinalIgnoreCase))
            return false;

        return long.TryParse(code[3..], NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0;
    }
}
