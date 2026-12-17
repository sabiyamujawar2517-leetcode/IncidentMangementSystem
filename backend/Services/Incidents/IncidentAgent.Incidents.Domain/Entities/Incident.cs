using IncidentAgent.Incidents.Domain.Enums;

namespace IncidentAgent.Incidents.Domain.Entities;

public class Incident
{
    public const int IncidentNumberMaxLength = 32;
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;

    public Guid Id { get; set; }
    public required string IncidentNumber { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public Priority Priority { get; set; }
    public Status Status { get; set; } = Status.Open;

    // References to data owned by other services. Plain ids only: no navigation property and no
    // foreign key, because categories, services and SLA policies live in the Catalog service's
    // database and users live in the Users service's database.
    public Guid CategoryId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid ReporterId { get; set; }
    public Guid? SlaPolicyId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }

    public ICollection<IncidentAssignment> Assignments { get; set; } = new List<IncidentAssignment>();
    public ICollection<IncidentComment> Comments { get; set; } = new List<IncidentComment>();
    public ICollection<IncidentHistory> History { get; set; } = new List<IncidentHistory>();
    public ICollection<IncidentAttachment> Attachments { get; set; } = new List<IncidentAttachment>();
}
