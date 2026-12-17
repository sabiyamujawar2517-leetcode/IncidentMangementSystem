using IncidentAgent.Incidents.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IncidentAgent.Incidents.Infrastructure.Persistence.Configurations;

public class IncidentConfiguration : IEntityTypeConfiguration<Incident>
{
    public void Configure(EntityTypeBuilder<Incident> builder)
    {
        builder.ToTable("Incidents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IncidentNumber).IsRequired().HasMaxLength(Incident.IncidentNumberMaxLength);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(Incident.TitleMaxLength);
        builder.Property(x => x.Description).IsRequired().HasMaxLength(Incident.DescriptionMaxLength);
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(x => x.IncidentNumber).IsUnique();
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.Priority);
        builder.HasIndex(x => x.CategoryId);
        builder.HasIndex(x => x.ServiceId);
        builder.HasIndex(x => x.ReporterId);
        builder.HasIndex(x => x.CreatedAtUtc);

        // CategoryId, ServiceId, ReporterId and SlaPolicyId point into other services' databases,
        // so there are deliberately no foreign keys for them. The service checks them over HTTP.
    }
}
