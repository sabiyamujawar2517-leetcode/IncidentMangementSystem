using MassTransit;
using Microsoft.Extensions.Configuration;

namespace IncidentAgent.Messaging;

public static class MessagingExtensions
{
    /// <summary>
    /// Uses RabbitMQ as the transport. Settings come from the "RabbitMq" section:
    /// Host (default localhost), Port (default 5672), VirtualHost (default /), Username, Password.
    /// Queues and exchanges are created from the registered consumers and message types.
    /// </summary>
    public static void UsingConfiguredRabbitMq(this IBusRegistrationConfigurator bus, IConfiguration configuration)
    {
        var section = configuration.GetSection("RabbitMq");
        var host = section["Host"] ?? "localhost";
        var port = ushort.TryParse(section["Port"], out var p) ? p : (ushort)5672;
        var virtualHost = section["VirtualHost"] ?? "/";
        var username = section["Username"] ?? throw new InvalidOperationException("RabbitMq:Username is not configured.");
        var password = section["Password"] ?? throw new InvalidOperationException("RabbitMq:Password is not configured.");

        bus.SetKebabCaseEndpointNameFormatter();
        bus.UsingRabbitMq((context, cfg) =>
        {
            cfg.Host(host, port, virtualHost, h =>
            {
                h.Username(username);
                h.Password(password);
            });
            cfg.ConfigureEndpoints(context);
        });
    }
}
