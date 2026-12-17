using IncidentAgent.Gateway;
using IncidentAgent.ServiceDefaults;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Routing: /api/incidents -> Incidents, /api/categories|services|sla-policies -> Catalog, /api/users -> Users.
var (routes, clusters) = GatewayRoutes.Build(builder.Configuration);
builder.Services.AddReverseProxy().LoadFromMemory(routes, clusters);

// Combined readiness: the gateway is ready only when every downstream service reports ready.
var health = builder.Services.AddHealthChecks();
foreach (var service in GatewayRoutes.HealthChecked)
{
    var uri = GatewayRoutes.ServiceUri(builder.Configuration, service);
    health.Add(new HealthCheckRegistration(
        service.ToLowerInvariant(),
        _ => new DownstreamHealthCheck(uri),
        HealthStatus.Unhealthy,
        [ServiceDefaultsExtensions.ReadyTag],
        TimeSpan.FromSeconds(5)));
}

// Only the front-ends may call the API from a browser. CORS lives here only; services are not browser-facing.
const string FrontendCorsPolicy = "Frontends";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5090", "http://localhost:4200"];
builder.Services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Optional JWT validation at the edge. Off until Authentication:Authority is set (the UIs have no login yet).
// When on, every proxied /api/* request needs a valid bearer token; the token is forwarded to the services.
var authority = builder.Configuration["Authentication:Authority"];
var requireAuthentication = !string.IsNullOrWhiteSpace(authority);
if (requireAuthentication)
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.Authority = authority;
            options.Audience = builder.Configuration["Authentication:Audience"];
            options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        });
    builder.Services.AddAuthorization();
}

var app = builder.Build();

app.UseServiceDefaults();
app.UseCors(FrontendCorsPolicy);
if (requireAuthentication)
{
    app.UseAuthentication();
    app.UseAuthorization();
}

app.MapGet("/api/hello", () => new HelloResponse("Hello from IncidentAgent API", DateTime.UtcNow))
    .WithName("GetHello");

var proxy = app.MapReverseProxy();
if (requireAuthentication) proxy.RequireAuthorization();

app.Run();

record HelloResponse(string Message, DateTime TimeUtc);
