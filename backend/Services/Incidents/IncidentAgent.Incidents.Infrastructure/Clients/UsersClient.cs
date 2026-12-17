using System.Net.Http.Json;
using IncidentAgent.Incidents.Application.Abstractions;

namespace IncidentAgent.Incidents.Infrastructure.Clients;

/// <summary>Calls the Users service. Looks up many users in one request: GET /api/users?ids=a&amp;ids=b.</summary>
internal sealed class UsersClient(HttpClient http) : IUsersClient
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IEnumerable<Guid> userIds, CancellationToken ct)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<Guid, string>();

        var query = string.Join("&", ids.Select(id => $"ids={id}"));
        var users = await http.GetFromJsonAsync<List<UserItem>>($"api/users?{query}", ct) ?? [];
        return users.ToDictionary(u => u.Id, u => u.DisplayName);
    }

    private sealed record UserItem(Guid Id, string DisplayName);
}
