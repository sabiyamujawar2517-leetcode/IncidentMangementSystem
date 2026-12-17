using IncidentAgent.Incidents.Application.Abstractions;
using MassTransit;

namespace IncidentAgent.Incidents.Infrastructure.Messaging;

/// <summary>
/// With the MassTransit bus outbox, the scoped IPublishEndpoint writes the message to the outbox tables of
/// IncidentsDbContext instead of sending it. It is saved by the next SaveChanges, in the same transaction as
/// the incident change, and a background service then delivers it to RabbitMQ.
/// </summary>
internal sealed class OutboxEventPublisher(IPublishEndpoint publishEndpoint) : IIntegrationEventPublisher
{
    public Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken ct) where TEvent : class =>
        publishEndpoint.Publish(integrationEvent, ct);
}
