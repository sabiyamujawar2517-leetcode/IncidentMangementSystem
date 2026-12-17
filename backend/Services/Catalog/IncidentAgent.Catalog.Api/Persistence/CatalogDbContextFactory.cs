using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IncidentAgent.Catalog.Api.Persistence;

/// <summary>
/// Used only by the dotnet-ef tools (migrations add / database update), so they do not have to start the
/// whole service (which needs RabbitMQ and other settings). The real connection string comes from configuration
/// at runtime; this fallback is only for generating migrations, which does not connect.
/// </summary>
public class CatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Port=5432;Database=incidentagent_catalog;Username=incidentagent";
        return new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(connectionString).Options);
    }
}
