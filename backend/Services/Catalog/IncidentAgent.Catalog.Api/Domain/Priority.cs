namespace IncidentAgent.Catalog.Api.Domain;

/// <summary>
/// Same values as the Incidents service's Priority. Each service keeps its own copy instead of sharing a
/// domain assembly; they are matched by name (enums are stored and sent as strings).
/// </summary>
public enum Priority
{
    P1Critical,
    P2High,
    P3Medium,
    P4Low
}
