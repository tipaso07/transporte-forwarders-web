using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TransporteForwarders.Api.Modules.Identity.Infrastructure;

internal enum RecoveryDeliveryResult { Accepted, Retry, Rejected }

internal sealed class ResendRecoveryEmail(HttpClient http, RecoveryDeliverySettings settings)
{
    private static readonly Uri Endpoint = new("https://api.resend.com/emails");

    internal async Task<RecoveryDeliveryResult> SendAsync(Guid deliveryId, string recipient, string link, CancellationToken ct)
    {
        if ((!settings.Live && !settings.Preview) || !settings.AllowsAddress(recipient))
            return RecoveryDeliveryResult.Rejected;

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        request.Headers.Add("Idempotency-Key", "password-recovery/" + deliveryId.ToString("N"));
        request.Content = JsonContent.Create(new
        {
            from = settings.From,
            to = new[] { recipient },
            subject = "Restablece tu contraseña de Transporte Forwarders",
            text = "Usa este enlace para elegir una contraseña nueva:\n\n" + link +
                "\n\nEl enlace se puede usar una vez y vence 30 minutos después de solicitarlo. " +
                "Si no pediste el cambio, puedes ignorar este correo."
        });

        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.IsSuccessStatusCode) return RecoveryDeliveryResult.Accepted;
            return (int)response.StatusCode is 408 or 409 or 429 or >= 500
                ? RecoveryDeliveryResult.Retry : RecoveryDeliveryResult.Rejected;
        }
        catch (HttpRequestException) { return RecoveryDeliveryResult.Retry; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return RecoveryDeliveryResult.Retry; }
    }

    // This handler never opens a socket. It validates the actual outbound request assembled by the adapter.
    internal sealed class PreviewHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method != HttpMethod.Post || request.RequestUri != Endpoint ||
                request.Headers.Authorization is not { Scheme: "Bearer", Parameter: "re_local_preview" } ||
                !request.Headers.TryGetValues("Idempotency-Key", out var keys) ||
                !keys.Single().StartsWith("password-recovery/", StringComparison.Ordinal) || request.Content is null)
                return new HttpResponseMessage(HttpStatusCode.BadRequest);

            using var payload = JsonDocument.Parse(await request.Content.ReadAsStreamAsync(ct));
            var root = payload.RootElement;
            var recipient = root.GetProperty("to").EnumerateArray().Single().GetString();
            var from = root.GetProperty("from").GetString();
            var body = root.GetProperty("text").GetString();
            var valid = recipient?.EndsWith("@example.invalid", StringComparison.OrdinalIgnoreCase) == true &&
                from == "Transporte Forwarders <no-responder@example.invalid>" &&
                body?.Contains("/restablecer#token=", StringComparison.Ordinal) == true &&
                !string.IsNullOrWhiteSpace(root.GetProperty("subject").GetString());
            return new HttpResponseMessage(valid ? HttpStatusCode.OK : HttpStatusCode.BadRequest);
        }
    }
}
