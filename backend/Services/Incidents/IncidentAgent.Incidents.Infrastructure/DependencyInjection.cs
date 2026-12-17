using IncidentAgent.Incidents.Application.Abstractions;
using IncidentAgent.Incidents.Application.Incidents;
using IncidentAgent.Incidents.Infrastructure.Clients;
using IncidentAgent.Incidents.Infrastructure.Messaging;
using IncidentAgent.Incidents.Infrastructure.Persistence;
using IncidentAgent.Incidents.Infrastructure.Services;
using IncidentAgent.Messaging;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IncidentAgent.Incidents.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

        services.AddDbContext<IncidentsDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IIncidentService, IncidentService>();

        // Other services, called over HTTP. Retries, timeouts and the circuit breaker come from
        // AddServiceDefaults (ConfigureHttpClientDefaults).
        services.AddMemoryCache();
        services.AddHttpClient<ICatalogClient, CatalogClient>(c => c.BaseAddress = ServiceUri(configuration, "Catalog"));
        services.AddHttpClient<IUsersClient, UsersClient>(c => c.BaseAddress = ServiceUri(configuration, "Users"));

        // Integration events: transactional outbox in this service's database, delivered to RabbitMQ.
        services.AddScoped<IIntegrationEventPublisher, OutboxEventPublisher>();
        services.AddMassTransit(bus =>
        {
            bus.AddEntityFrameworkOutbox<IncidentsDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.UseBusOutbox();
            });
            bus.UsingConfiguredRabbitMq(configuration);
        });

        return services;
    }

    private static Uri ServiceUri(IConfiguration configuration, string name)
    {
        var value = configuration[$"Services:{name}"]
            ?? throw new InvalidOperationException($"Services:{name} (base URL of the {name} service) is not configured.");
        return new Uri(value.EndsWith('/') ? value : value + "/");
    }
}
