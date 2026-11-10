using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Crm.Application.Abstractions.Services;

namespace Crm.Infrastructure.Messaging;

/// <summary>
/// Typed HttpClient for outgoing webhooks. Timeouts, retries and the circuit breaker are
/// configured once in DependencyInjection (AddResilienceHandler), so a slow or dead receiver
/// can never hang a worker thread.
/// Receivers verify <c>X-Crm-Signature: sha256=HMAC(secret, timestamp.body)</c>.
/// </summary>
internal sealed class WebhookSender(HttpClient http, TimeProvider timeProvider) : IWebhookSender
{
    public async Task SendAsync(string url, string secret, string eventName, string payloadJson, CancellationToken cancellationToken)
    {
        var timestamp = timeProvider.GetUtcNow().ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var signature = Convert.ToHexString(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{payloadJson}"))).ToLowerInvariant();

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-Crm-Event", eventName);
        request.Headers.Add("X-Crm-Timestamp", timestamp);
        request.Headers.Add("X-Crm-Signature", $"sha256={signature}");
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Crm-Webhooks", "1.0"));

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode(); // non-2xx → exception → job retried with back-off
    }
}
