using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IncidentAgent.Users.Api.Persistence;

/// <summary>
/// Used only by the dotnet-ef tools (migrations add / database update), so they do not have to start the
/// whole service (which needs RabbitMQ and other settings). The real connection string comes from configuration
/// at runtime; this fallback is only for generating migrations, which does not connect.
/// </summary>
public class UsersDbContextFactory : IDesignTimeDbContextFactory<UsersDbContext>
{
    public UsersDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Port=5432;Database=incidentagent_users;Username=incidentagent";
        return new UsersDbContext(new DbContextOptionsBuilder<UsersDbContext>().UseNpgsql(connectionString).Options);
    }
}
