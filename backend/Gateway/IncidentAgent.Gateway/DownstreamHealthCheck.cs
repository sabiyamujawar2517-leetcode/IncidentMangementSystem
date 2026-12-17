using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace IncidentAgent.Gateway;

/// <summary>Healthy when the downstream service's own GET /health/ready returns 2xx.</summary>
public sealed class DownstreamHealthCheck(Uri serviceUri) : IHealthCheck
{
    // A dedicated client without the retry pipeline that AddServiceDefaults puts on factory clients:
    // a health probe should answer fast instead of retrying. Shared and long-lived on purpose.
    private static readonly HttpClient Http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            using var response = await Http.GetAsync(new Uri(serviceUri, "health/ready"), ct);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy($"{serviceUri} returned {(int)response.StatusCode}.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return HealthCheckResult.Unhealthy($"{serviceUri} is unreachable: {ex.Message}");
        }
    }
}
