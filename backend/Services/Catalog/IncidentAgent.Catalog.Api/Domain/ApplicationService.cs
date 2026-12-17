namespace IncidentAgent.Catalog.Api.Domain;

public class ApplicationService
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public string? OwnerTeam { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
