using IncidentAgent.Messaging;
using IncidentAgent.Notifications.Consumers;
using IncidentAgent.Notifications.Senders;
using IncidentAgent.ServiceDefaults;
using MassTransit;

// Notifications service: reacts to incident events published by the Incidents service.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var usersBaseUrl = builder.Configuration["Services:Users"]
    ?? throw new InvalidOperationException("Services:Users (base URL of the Users service) is not configured.");
builder.Services.AddHttpClient<UsersClient>(c => c.BaseAddress = new Uri(usersBaseUrl.TrimEnd('/') + "/"));
builder.Services.AddSingleton<INotificationSender, LoggingNotificationSender>();

builder.Services.AddMassTransit(bus =>
{
    bus.AddConsumer<IncidentCreatedConsumer>();
    bus.AddConsumer<IncidentAssignedConsumer>();
    bus.AddConsumer<IncidentStatusChangedConsumer>();

    // Retry each failed message 5 times with growing delays, then move it to the "_error" queue.
    bus.AddConfigureEndpointsCallback((_, _, endpoint) =>
        endpoint.UseMessageRetry(r => r.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(2))));

    bus.UsingConfiguredRabbitMq(builder.Configuration);
});

var app = builder.Build();

app.UseServiceDefaults();

app.Run();
