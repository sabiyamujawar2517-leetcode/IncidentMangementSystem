namespace IncidentAgent.Incidents.Domain.Entities;

public class IncidentAssignment
{
    public Guid Id { get; set; }

    public Guid IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;

    /// <summary>User id owned by the Users service.</summary>
    public Guid AssigneeId { get; set; }

    /// <summary>User id owned by the Users service.</summary>
    public Guid? AssignedById { get; set; }

    public DateTime AssignedAtUtc { get; set; }
    public DateTime? UnassignedAtUtc { get; set; }
}
