using System.Net.Http.Json;
using IncidentAgent.Incidents.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace IncidentAgent.Incidents.Infrastructure.Clients;

/// <summary>
/// Calls the Catalog service. Categories and services are small, rarely changing lists, so the whole
/// list is cached for a minute. An id that is not in the cache triggers one refresh before it is
/// reported as missing, so a category created a moment ago is still accepted.
/// </summary>
internal sealed class CatalogClient(HttpClient http, IMemoryCache cache) : ICatalogClient
{
    private const string CategoriesPath = "api/categories";
    private const string ServicesPath = "api/services";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);

    public Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(CancellationToken ct) =>
        GetNamesAsync(CategoriesPath, forceRefresh: false, ct);

    public Task<IReadOnlyDictionary<Guid, string>> GetServiceNamesAsync(CancellationToken ct) =>
        GetNamesAsync(ServicesPath, forceRefresh: false, ct);

    public Task<bool> CategoryExistsAsync(Guid categoryId, CancellationToken ct) => ExistsAsync(CategoriesPath, categoryId, ct);

    public Task<bool> ServiceExistsAsync(Guid serviceId, CancellationToken ct) => ExistsAsync(ServicesPath, serviceId, ct);

    private async Task<bool> ExistsAsync(string path, Guid id, CancellationToken ct) =>
        (await GetNamesAsync(path, forceRefresh: false, ct)).ContainsKey(id)
        || (await GetNamesAsync(path, forceRefresh: true, ct)).ContainsKey(id);

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(string path, bool forceRefresh, CancellationToken ct)
    {
        var key = $"catalog:{path}";
        if (!forceRefresh && cache.TryGetValue(key, out IReadOnlyDictionary<Guid, string>? cached) && cached is not null)
            return cached;

        var items = await http.GetFromJsonAsync<List<NamedItem>>(path, ct) ?? [];
        IReadOnlyDictionary<Guid, string> names = items.ToDictionary(i => i.Id, i => i.Name);
        cache.Set(key, names, CacheDuration);
        return names;
    }

    private sealed record NamedItem(Guid Id, string Name);
}
