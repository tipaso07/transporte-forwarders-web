using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace TransporteForwarders.Api.Modules.Identity.Presentation;

public sealed class TurnstileVerifier(HttpClient client, IConfiguration configuration, IWebHostEnvironment environment)
{
    public Task<bool> VerifyAsync(string? token, CancellationToken ct) =>
        VerifyCoreAsync(token, configuration["Turnstile:Secret"], configuration["Turnstile:Hostname"], "portal-login", ct);

    public Task<bool> VerifyCustomerAccessAsync(string? token, CancellationToken ct) =>
        VerifyCoreAsync(token, configuration["Turnstile:Secret"], configuration["Turnstile:Hostname"], "customer-access", ct);

    public Task<bool> VerifyRecoveryAsync(string? token, CancellationToken ct) =>
        VerifyCoreAsync(token, configuration["Turnstile:Secret"], configuration["Turnstile:Hostname"], "password-recovery", ct);

    public Task<bool> VerifyTrackingAsync(string? token, CancellationToken ct) =>
        VerifyCoreAsync(token, configuration["Tracking:TurnstileSecret"], configuration["Tracking:TurnstileHostname"], "public-tracking", ct);

    private async Task<bool> VerifyCoreAsync(string? token, string? secret, string? hostname, string action, CancellationToken ct)
    {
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
                && string.Equals(result.Action, action, StringComparison.Ordinal)
                && string.Equals(result.Hostname, hostname, StringComparison.OrdinalIgnoreCase);
        }
        catch (HttpRequestException) { return false; }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return false; }
    }
    private sealed record Verification([property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("action")] string? Action, [property: JsonPropertyName("hostname")] string? Hostname);
}