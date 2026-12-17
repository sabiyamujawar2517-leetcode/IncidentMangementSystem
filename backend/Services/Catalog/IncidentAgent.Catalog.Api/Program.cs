using IncidentAgent.Catalog.Api.Endpoints;
using IncidentAgent.Catalog.Api.Persistence;
using IncidentAgent.ServiceDefaults;
using Microsoft.EntityFrameworkCore;

// Catalog service: owns incident categories, application services and SLA policies.
// Not called by browsers directly; the API gateway forwards /api/categories, /api/services
// and /api/sla-policies here. The Incidents service also calls it to validate and display references.
var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

builder.AddServiceDefaults();
builder.Services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgres", tags: [ServiceDefaultsExtensions.ReadyTag]);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Creates the incidentagent_catalog database on first run, applies migrations and seeds reference data.
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    await db.Database.MigrateAsync();
    await CatalogDataSeeder.SeedAsync(db, CancellationToken.None);
}

app.UseServiceDefaults();
app.MapCatalogEndpoints();

app.Run();
