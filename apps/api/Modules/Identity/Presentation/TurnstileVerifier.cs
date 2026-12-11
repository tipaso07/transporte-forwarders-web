using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace TransporteForwarders.Api.Modules.Identity.Presentation;

public sealed class TurnstileVerifier(HttpClient client, IConfiguration configuration, IWebHostEnvironment environment)
{
    public async Task<bool> VerifyAsync(string? token, CancellationToken ct)
    {
        var secret = configuration["Turnstile:Secret"];
        if (string.IsNullOrWhiteSpace(secret)) return environment.IsDevelopment();
        if (string.IsNullOrWhiteSpace(token) || token.Length > 2048) return false;
        try
        {
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = secret, ["response"] = token
            });
            using var response = await client.PostAsync("https://challenges.cloudflare.com/turnstile/v0/siteverify", content, ct);
            var result = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<Verification>(cancellationToken: ct) : null;
            return result is { Success: true }
                && string.Equals(result.Action, "portal-login", StringComparison.Ordinal)
                && string.Equals(result.Hostname, configuration["Turnstile:Hostname"], StringComparison.OrdinalIgnoreCase);
        }
        catch (HttpRequestException) { return false; }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return false; }
    }
    private sealed record Verification([property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("action")] string? Action, [property: JsonPropertyName("hostname")] string? Hostname);
}