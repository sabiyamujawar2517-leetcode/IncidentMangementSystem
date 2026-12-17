namespace IncidentAgent.Incidents.Application.Abstractions;

/// <summary>
/// Read access to users, which are owned by the Users service.
/// Implemented over HTTP; a failure to reach Users surfaces as HTTP 503 from this service.
/// </summary>
public interface IUsersClient
{
    /// <summary>User id to display name, for the ids that exist. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IEnumerable<Guid> userIds, CancellationToken ct);
}
