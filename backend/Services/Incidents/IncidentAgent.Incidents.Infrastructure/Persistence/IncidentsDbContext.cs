using IncidentAgent.Incidents.Domain.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace IncidentAgent.Incidents.Infrastructure.Persistence;

/// <summary>The Incidents service's own database. No other service reads or writes it.</summary>
public class IncidentsDbContext(DbContextOptions<IncidentsDbContext> options) : DbContext(options)
{
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<IncidentAssignment> IncidentAssignments => Set<IncidentAssignment>();
    public DbSet<IncidentComment> IncidentComments => Set<IncidentComment>();
    public DbSet<IncidentHistory> IncidentHistory => Set<IncidentHistory>();
    public DbSet<IncidentAttachment> IncidentAttachments => Set<IncidentAttachment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>("incident_number_seq");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IncidentsDbContext).Assembly);

        // Transactional outbox tables (MassTransit). Integration events are written in the same
        // transaction as the incident change and delivered to RabbitMQ afterwards.
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
