namespace IncidentAgent.Incidents.Domain.Entities;

public class IncidentHistory
{
    public Guid Id { get; set; }

    public Guid IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;

    /// <summary>User id owned by the Users service.</summary>
    public Guid? ChangedById { get; set; }

    public required string FieldName { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime ChangedAtUtc { get; set; }
}
