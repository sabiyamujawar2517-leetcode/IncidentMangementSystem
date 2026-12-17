namespace IncidentAgent.Contracts.Incidents;

// Published by the Incidents service through its transactional outbox, so an event is sent
// only if the database change that caused it was committed. Enums travel as strings.

public record IncidentCreated(
    Guid IncidentId,
    string IncidentNumber,
    string Title,
    string Priority,
    Guid CategoryId,
    Guid ServiceId,
    Guid ReporterId,
    Guid? ActorUserId,
    DateTime OccurredAtUtc);

public record IncidentUpdated(
    Guid IncidentId,
    string IncidentNumber,
    string Title,
    string Priority,
    Guid CategoryId,
    Guid ServiceId,
    Guid? ActorUserId,
    DateTime OccurredAtUtc);

public record IncidentAssigned(
    Guid IncidentId,
    string IncidentNumber,
    string Title,
    Guid AssigneeId,
    Guid? PreviousAssigneeId,
    Guid? ActorUserId,
    DateTime OccurredAtUtc);

public record IncidentStatusChanged(
    Guid IncidentId,
    string IncidentNumber,
    string Title,
    string OldStatus,
    string NewStatus,
    Guid ReporterId,
    Guid? ActorUserId,
    DateTime OccurredAtUtc);

public record IncidentCommentAdded(
    Guid IncidentId,
    string IncidentNumber,
    Guid CommentId,
    Guid AuthorId,
    DateTime OccurredAtUtc);
