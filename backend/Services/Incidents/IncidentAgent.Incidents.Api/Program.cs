using IncidentAgent.Incidents.Api.Endpoints;
using IncidentAgent.Incidents.Infrastructure;
using IncidentAgent.Incidents.Infrastructure.Persistence;
using IncidentAgent.ServiceDefaults;
using Microsoft.EntityFrameworkCore;

// Incidents service: owns incidents, assignments, comments, history and attachments.
// Not called by browsers directly; the API gateway forwards /api/incidents/* here.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("Postgres")!, name: "postgres", tags: [ServiceDefaultsExtensions.ReadyTag]);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Creates the incidentagent_incidents database on first run and applies pending migrations.
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<IncidentsDbContext>().Database.MigrateAsync();
}

app.UseServiceDefaults();
app.MapIncidentEndpoints();

app.Run();
