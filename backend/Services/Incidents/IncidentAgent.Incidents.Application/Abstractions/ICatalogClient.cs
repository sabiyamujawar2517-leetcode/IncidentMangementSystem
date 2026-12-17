namespace IncidentAgent.Incidents.Application.Abstractions;

/// <summary>
/// Read access to categories and application services, which are owned by the Catalog service.
/// Implemented over HTTP; a failure to reach Catalog surfaces as HTTP 503 from this service.
/// </summary>
public interface ICatalogClient
{
    /// <summary>Category id to name, for every category.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(CancellationToken ct);

    /// <summary>Application service id to name, for every service.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetServiceNamesAsync(CancellationToken ct);

    Task<bool> CategoryExistsAsync(Guid categoryId, CancellationToken ct);
    Task<bool> ServiceExistsAsync(Guid serviceId, CancellationToken ct);
}
