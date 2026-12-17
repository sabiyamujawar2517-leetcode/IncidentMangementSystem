using System.Net;
using System.Net.Http.Json;

namespace IncidentAgent.Notifications.Senders;

/// <summary>Finds notification recipients in the Users service.</summary>
public sealed class UsersClient(HttpClient http)
{
    /// <summary>Returns null when the user does not exist. Throws when the Users service cannot be reached,
    /// so the message is retried instead of being dropped.</summary>
    public async Task<Recipient?> FindAsync(Guid userId, CancellationToken ct)
    {
        using var response = await http.GetAsync($"api/users/{userId}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();

        var user = await response.Content.ReadFromJsonAsync<UserItem>(ct);
        return user is { IsActive: true } ? new Recipient(user.Id, user.Email, user.DisplayName) : null;
    }

    private sealed record UserItem(Guid Id, string Email, string DisplayName, bool IsActive);
}
