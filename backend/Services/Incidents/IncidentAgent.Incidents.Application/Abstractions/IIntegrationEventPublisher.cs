namespace IncidentAgent.Incidents.Application.Abstractions;

/// <summary>
/// Publishes integration events (IncidentAgent.Contracts) to other services.
/// Events are stored in the transactional outbox and are only sent if the next SaveChanges succeeds,
/// so call this before saving.
/// </summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken ct) where TEvent : class;
}
