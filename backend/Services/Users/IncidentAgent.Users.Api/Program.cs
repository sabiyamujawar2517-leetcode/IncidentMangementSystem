using IncidentAgent.ServiceDefaults;
using IncidentAgent.Users.Api.Endpoints;
using IncidentAgent.Users.Api.Persistence;
using Microsoft.EntityFrameworkCore;

// Users service: owns users. The API gateway forwards /api/users/* here. The Incidents service calls it
// to validate user ids and show display names; the Notifications service calls it to find recipients.
var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

builder.AddServiceDefaults();
builder.Services.AddDbContext<UsersDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgres", tags: [ServiceDefaultsExtensions.ReadyTag]);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Creates the incidentagent_users database on first run, applies migrations and seeds users.
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
    await db.Database.MigrateAsync();
    await UsersDataSeeder.SeedAsync(db, CancellationToken.None);
}

app.UseServiceDefaults();
app.MapUserEndpoints();

app.Run();
