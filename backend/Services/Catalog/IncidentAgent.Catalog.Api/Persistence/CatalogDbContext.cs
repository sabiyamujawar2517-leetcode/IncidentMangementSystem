using IncidentAgent.Catalog.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace IncidentAgent.Catalog.Api.Persistence;

/// <summary>The Catalog service's own database. No other service reads or writes it.</summary>
public class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<IncidentCategory> IncidentCategories => Set<IncidentCategory>();
    public DbSet<ApplicationService> ApplicationServices => Set<ApplicationService>();
    public DbSet<SlaPolicy> SlaPolicies => Set<SlaPolicy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);
}
