using Yarp.ReverseProxy.Configuration;

namespace IncidentAgent.Gateway;

/// <summary>
/// Which service owns which URL. Routes are built in code from the "Services" section, so each service's
/// address is configured in one place (also used by the downstream health checks).
/// </summary>
public static class GatewayRoutes
{
    /// <summary>Service name to the path prefixes it owns. A catch-all also matches the bare prefix.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> OwnedPaths = new Dictionary<string, string[]>
    {
        ["Incidents"] = ["/api/incidents"],
        ["Catalog"] = ["/api/categories", "/api/services", "/api/sla-policies"],
        ["Users"] = ["/api/users"],
    };

    /// <summary>Every downstream service the gateway checks in /health/ready (Notifications has no routes).</summary>
    public static readonly string[] HealthChecked = ["Incidents", "Catalog", "Users", "Notifications"];

    public static Uri ServiceUri(IConfiguration configuration, string service)
    {
        var value = configuration[$"Services:{service}"]
            ?? throw new InvalidOperationException($"Services:{service} (base URL of the {service} service) is not configured.");
        return new Uri(value.TrimEnd('/') + "/");
    }

    public static (IReadOnlyList<RouteConfig> Routes, IReadOnlyList<ClusterConfig> Clusters) Build(IConfiguration configuration)
    {
        var routes = new List<RouteConfig>();
        var clusters = new List<ClusterConfig>();

        foreach (var (service, prefixes) in OwnedPaths)
        {
            var clusterId = service.ToLowerInvariant();
            clusters.Add(new ClusterConfig
            {
                ClusterId = clusterId,
                Destinations = new Dictionary<string, DestinationConfig>
                {
                    ["primary"] = new() { Address = ServiceUri(configuration, service).ToString() }
                }
            });

            routes.AddRange(prefixes.Select(prefix => new RouteConfig
            {
                RouteId = $"{clusterId}{prefix.Replace('/', '-')}",
                ClusterId = clusterId,
                Match = new RouteMatch { Path = $"{prefix}/{{**rest}}" }
            }));
        }

        return (routes, clusters);
    }
}
