using IncidentAgent.Contracts.Incidents;
using IncidentAgent.Incidents.Application.Abstractions;
using IncidentAgent.Incidents.Application.Common;
using IncidentAgent.Incidents.Application.Incidents;
using IncidentAgent.Incidents.Domain.Entities;
using IncidentAgent.Incidents.Domain.Enums;
using IncidentAgent.Incidents.Domain.Rules;
using IncidentAgent.Incidents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace IncidentAgent.Incidents.Infrastructure.Services;

/// <summary>
/// Incident use cases. Incident data comes from this service's own database. Category, service and user
/// names and existence checks come from the Catalog and Users services over HTTP, because those services
/// own that data. Every state change publishes an integration event through the transactional outbox.
/// </summary>
public class IncidentService(
    IncidentsDbContext db,
    ICatalogClient catalog,
    IUsersClient users,
    IIntegrationEventPublisher events) : IIncidentService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    /// <summary>Shown when a referenced record no longer exists in the service that owns it.</summary>
    public const string UnknownName = "(unknown)";

    public async Task<Result<IncidentDto>> CreateAsync(CreateIncidentRequest r, CancellationToken ct)
    {
        var errors = new ValidationErrors();
        ValidateFields(errors, r.Title, r.Description, r.Priority);
        await ValidateReferencesAsync(errors, r.CategoryId, r.ServiceId, ct);
        await ValidateUsersAsync(errors, ct,
            ("reporterId", r.ReporterId, "Reporter does not exist."),
            ("actorUserId", r.ActorUserId, "Actor user does not exist."));
        if (errors.HasErrors) return Result<IncidentDto>.Validation(errors.ToDictionary());

        var sequence = (await db.Database
            .SqlQueryRaw<long>("SELECT nextval('incident_number_seq') AS \"Value\"")
            .ToListAsync(ct))[0];

        var now = DateTime.UtcNow;
        var incident = new Incident
        {
            IncidentNumber = $"INC-{now.Year}-{sequence:D6}",
            Title = r.Title!.Trim(),
            Description = r.Description!.Trim(),
            Priority = r.Priority!.Value,
            Status = Status.Open,
            CategoryId = r.CategoryId,
            ServiceId = r.ServiceId,
            ReporterId = r.ReporterId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Incidents.Add(incident);
        AddHistory(incident.Id, "Created", null, incident.IncidentNumber, r.ActorUserId ?? r.ReporterId, now);

        await events.PublishAsync(new IncidentCreated(
            incident.Id, incident.IncidentNumber, incident.Title, incident.Priority.ToString(),
            incident.CategoryId, incident.ServiceId, incident.ReporterId, r.ActorUserId, now), ct);

        var conflict = await SaveAsync<IncidentDto>(ct);
        return conflict ?? await GetAsync(incident.Id, ct);
    }

    public async Task<Result<IncidentDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Incidents.AsNoTracking()
            .Where(i => i.Id == id)
            .Select(i => new IncidentRow(
                i.Id, i.IncidentNumber, i.Title, i.Description, i.Priority, i.Status,
                i.CategoryId, i.ServiceId, i.ReporterId,
                i.Assignments.Where(a => a.UnassignedAtUtc == null).Select(a => (Guid?)a.AssigneeId).FirstOrDefault(),
                i.CreatedAtUtc, i.UpdatedAtUtc, i.ResolvedAtUtc, i.ClosedAtUtc))
            .FirstOrDefaultAsync(ct);
        if (row is null) return IncidentNotFound<IncidentDto>(id);

        var categoriesTask = catalog.GetCategoryNamesAsync(ct);
        var servicesTask = catalog.GetServiceNamesAsync(ct);
        var userIds = row.AssigneeId is { } assigneeId ? new[] { row.ReporterId, assigneeId } : [row.ReporterId];
        var usersTask = users.GetDisplayNamesAsync(userIds, ct);
        await Task.WhenAll(categoriesTask, servicesTask, usersTask);
        var userNames = usersTask.Result;

        return Result<IncidentDto>.Success(new IncidentDto(
            row.Id, row.IncidentNumber, row.Title, row.Description, row.Priority, row.Status,
            row.CategoryId, categoriesTask.Result.GetValueOrDefault(row.CategoryId, UnknownName),
            row.ServiceId, servicesTask.Result.GetValueOrDefault(row.ServiceId, UnknownName),
            row.ReporterId, userNames.GetValueOrDefault(row.ReporterId, UnknownName),
            row.AssigneeId, row.AssigneeId is { } a ? userNames.GetValueOrDefault(a, UnknownName) : null,
            row.CreatedAtUtc, row.UpdatedAtUtc, row.ResolvedAtUtc, row.ClosedAtUtc));
    }

    public async Task<Result<PagedResult<IncidentListItemDto>>> ListAsync(IncidentListQuery q, CancellationToken ct)
    {
        var page = q.Page ?? 1;
        var pageSize = q.PageSize ?? DefaultPageSize;
        var errors = new ValidationErrors();
        if (page < 1) errors.Add("page", "page must be 1 or greater.");
        if (pageSize is < 1 or > MaxPageSize) errors.Add("pageSize", $"pageSize must be between 1 and {MaxPageSize}.");
        if (errors.HasErrors) return Result<PagedResult<IncidentListItemDto>>.Validation(errors.ToDictionary());

        var query = db.Incidents.AsNoTracking();
        if (q.Status is { } status) query = query.Where(i => i.Status == status);
        if (q.Priority is { } priority) query = query.Where(i => i.Priority == priority);
        if (q.CategoryId is { } categoryId) query = query.Where(i => i.CategoryId == categoryId);
        if (q.ServiceId is { } serviceId) query = query.Where(i => i.ServiceId == serviceId);
        if (q.AssignedToId is { } assigneeId)
            query = query.Where(i => i.Assignments.Any(a => a.UnassignedAtUtc == null && a.AssigneeId == assigneeId));

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(i => i.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new
            {
                i.Id, i.IncidentNumber, i.Title, i.Priority, i.Status, i.CategoryId, i.ServiceId,
                AssigneeId = i.Assignments.Where(a => a.UnassignedAtUtc == null).Select(a => (Guid?)a.AssigneeId).FirstOrDefault(),
                i.CreatedAtUtc
            })
            .ToListAsync(ct);

        var categoriesTask = catalog.GetCategoryNamesAsync(ct);
        var servicesTask = catalog.GetServiceNamesAsync(ct);
        var usersTask = users.GetDisplayNamesAsync(rows.Where(x => x.AssigneeId is not null).Select(x => x.AssigneeId!.Value), ct);
        await Task.WhenAll(categoriesTask, servicesTask, usersTask);

        var items = rows.Select(x => new IncidentListItemDto(
                x.Id, x.IncidentNumber, x.Title, x.Priority, x.Status,
                categoriesTask.Result.GetValueOrDefault(x.CategoryId, UnknownName),
                servicesTask.Result.GetValueOrDefault(x.ServiceId, UnknownName),
                x.AssigneeId is { } a ? usersTask.Result.GetValueOrDefault(a, UnknownName) : null,
                x.CreatedAtUtc))
            .ToList();

        return Result<PagedResult<IncidentListItemDto>>.Success(new PagedResult<IncidentListItemDto>(items, total, page, pageSize));
    }

    public async Task<Result<IncidentDto>> UpdateAsync(Guid id, UpdateIncidentRequest r, CancellationToken ct)
    {
        var incident = await db.Incidents.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (incident is null) return IncidentNotFound<IncidentDto>(id);
        if (incident.Status == Status.Closed) return Result<IncidentDto>.Conflict("Closed incidents cannot be updated.");

        var errors = new ValidationErrors();
        ValidateFields(errors, r.Title, r.Description, r.Priority);
        await ValidateReferencesAsync(errors, r.CategoryId, r.ServiceId, ct);
        await ValidateUsersAsync(errors, ct, ("actorUserId", r.ActorUserId, "Actor user does not exist."));
        if (errors.HasErrors) return Result<IncidentDto>.Validation(errors.ToDictionary());

        var now = DateTime.UtcNow;
        if (incident.Priority != r.Priority)
            AddHistory(id, "Priority", incident.Priority.ToString(), r.Priority!.Value.ToString(), r.ActorUserId, now);
        if (incident.CategoryId != r.CategoryId)
            AddHistory(id, "CategoryId", incident.CategoryId.ToString(), r.CategoryId.ToString(), r.ActorUserId, now);
        if (incident.ServiceId != r.ServiceId)
            AddHistory(id, "ServiceId", incident.ServiceId.ToString(), r.ServiceId.ToString(), r.ActorUserId, now);

        // Explicit allow-list: Id, IncidentNumber, CreatedAtUtc and Status are never touched here.
        incident.Title = r.Title!.Trim();
        incident.Description = r.Description!.Trim();
        incident.Priority = r.Priority!.Value;
        incident.CategoryId = r.CategoryId;
        incident.ServiceId = r.ServiceId;
        incident.UpdatedAtUtc = now;

        await events.PublishAsync(new IncidentUpdated(
            id, incident.IncidentNumber, incident.Title, incident.Priority.ToString(),
            incident.CategoryId, incident.ServiceId, r.ActorUserId, now), ct);

        return await SaveAsync<IncidentDto>(ct) ?? await GetAsync(id, ct);
    }

    public async Task<Result<IncidentDto>> AssignAsync(Guid id, AssignIncidentRequest r, CancellationToken ct)
    {
        var incident = await db.Incidents
            .Include(i => i.Assignments.Where(a => a.UnassignedAtUtc == null))
            .FirstOrDefaultAsync(i => i.Id == id, ct);
        if (incident is null) return IncidentNotFound<IncidentDto>(id);
        if (incident.Status == Status.Closed) return Result<IncidentDto>.Conflict("Closed incidents cannot be assigned.");

        var errors = new ValidationErrors();
        await ValidateUsersAsync(errors, ct,
            ("assigneeId", r.AssigneeId, "Assignee does not exist."),
            ("actorUserId", r.ActorUserId, "Actor user does not exist."));
        if (errors.HasErrors) return Result<IncidentDto>.Validation(errors.ToDictionary());

        var current = incident.Assignments.FirstOrDefault();
        if (current?.AssigneeId == r.AssigneeId)
            return Result<IncidentDto>.Conflict("Incident is already assigned to this user.");

        var now = DateTime.UtcNow;
        if (current is not null) current.UnassignedAtUtc = now;
        db.IncidentAssignments.Add(new IncidentAssignment
        {
            IncidentId = id,
            AssigneeId = r.AssigneeId,
            AssignedById = r.ActorUserId,
            AssignedAtUtc = now
        });
        AddHistory(id, "Assignee", current?.AssigneeId.ToString(), r.AssigneeId.ToString(), r.ActorUserId, now);
        await events.PublishAsync(new IncidentAssigned(
            id, incident.IncidentNumber, incident.Title, r.AssigneeId, current?.AssigneeId, r.ActorUserId, now), ct);

        if (incident.Status == Status.Open)
        {
            AddHistory(id, "Status", incident.Status.ToString(), Status.Assigned.ToString(), r.ActorUserId, now);
            await events.PublishAsync(new IncidentStatusChanged(
                id, incident.IncidentNumber, incident.Title, incident.Status.ToString(), Status.Assigned.ToString(),
                incident.ReporterId, r.ActorUserId, now), ct);
            incident.Status = Status.Assigned;
        }
        incident.UpdatedAtUtc = now;

        return await SaveAsync<IncidentDto>(ct) ?? await GetAsync(id, ct);
    }

    public async Task<Result<IncidentDto>> ChangeStatusAsync(Guid id, ChangeStatusRequest r, CancellationToken ct)
    {
        var errors = new ValidationErrors();
        if (r.NewStatus is null) errors.Add("newStatus", "newStatus is required.");
        if (r.Note is not null)
        {
            errors.Required("note", r.Note, IncidentComment.BodyMaxLength);
            if (r.ActorUserId is null) errors.Add("actorUserId", "actorUserId is required when a note is provided.");
        }
        await ValidateUsersAsync(errors, ct, ("actorUserId", r.ActorUserId, "Actor user does not exist."));
        if (errors.HasErrors) return Result<IncidentDto>.Validation(errors.ToDictionary());

        var incident = await db.Incidents.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (incident is null) return IncidentNotFound<IncidentDto>(id);

        var from = incident.Status;
        var to = r.NewStatus!.Value;
        if (!IncidentStatusTransitions.CanTransition(from, to))
            return Result<IncidentDto>.Conflict($"Status cannot change from {from} to {to}.");

        var now = DateTime.UtcNow;
        incident.Status = to;
        incident.UpdatedAtUtc = now;
        if (to == Status.Resolved) incident.ResolvedAtUtc = now;
        if (from == Status.Resolved && to == Status.Investigating) incident.ResolvedAtUtc = null;
        if (to == Status.Closed) incident.ClosedAtUtc = now;

        AddHistory(id, "Status", from.ToString(), to.ToString(), r.ActorUserId, now);
        await events.PublishAsync(new IncidentStatusChanged(
            id, incident.IncidentNumber, incident.Title, from.ToString(), to.ToString(), incident.ReporterId, r.ActorUserId, now), ct);

        if (r.Note is not null)
        {
            var comment = new IncidentComment
            {
                IncidentId = id, AuthorId = r.ActorUserId!.Value, Body = r.Note.Trim(), CreatedAtUtc = now
            };
            db.IncidentComments.Add(comment);
            await events.PublishAsync(new IncidentCommentAdded(id, incident.IncidentNumber, comment.Id, comment.AuthorId, now), ct);
        }

        return await SaveAsync<IncidentDto>(ct) ?? await GetAsync(id, ct);
    }

    public async Task<Result<IncidentCommentDto>> AddCommentAsync(Guid id, AddCommentRequest r, CancellationToken ct)
    {
        var incident = await db.Incidents.AsNoTracking()
            .Where(i => i.Id == id)
            .Select(i => new { i.Status, i.IncidentNumber })
            .FirstOrDefaultAsync(ct);
        if (incident is null) return IncidentNotFound<IncidentCommentDto>(id);
        if (incident.Status == Status.Closed) return Result<IncidentCommentDto>.Conflict("Closed incidents cannot be commented on.");

        var errors = new ValidationErrors();
        errors.Required("body", r.Body, IncidentComment.BodyMaxLength);
        var names = await ValidateUsersAsync(errors, ct, ("authorId", r.AuthorId, "Author does not exist."));
        if (errors.HasErrors) return Result<IncidentCommentDto>.Validation(errors.ToDictionary());

        var comment = new IncidentComment
        {
            IncidentId = id, AuthorId = r.AuthorId, Body = r.Body!.Trim(), CreatedAtUtc = DateTime.UtcNow
        };
        db.IncidentComments.Add(comment);
        await events.PublishAsync(new IncidentCommentAdded(id, incident.IncidentNumber, comment.Id, comment.AuthorId, comment.CreatedAtUtc), ct);

        return await SaveAsync<IncidentCommentDto>(ct) ?? Result<IncidentCommentDto>.Success(new IncidentCommentDto(
            comment.Id, id, comment.AuthorId, names[r.AuthorId], comment.Body, comment.CreatedAtUtc));
    }

    public async Task<Result<IReadOnlyList<IncidentHistoryDto>>> GetHistoryAsync(Guid id, CancellationToken ct)
    {
        if (!await db.Incidents.AnyAsync(i => i.Id == id, ct)) return IncidentNotFound<IReadOnlyList<IncidentHistoryDto>>(id);

        var rows = await db.IncidentHistory.AsNoTracking()
            .Where(h => h.IncidentId == id)
            .OrderBy(h => h.ChangedAtUtc)
            .ToListAsync(ct);

        var names = await users.GetDisplayNamesAsync(rows.Where(h => h.ChangedById is not null).Select(h => h.ChangedById!.Value), ct);

        IReadOnlyList<IncidentHistoryDto> history = rows.Select(h => new IncidentHistoryDto(
                h.Id, h.FieldName, h.OldValue, h.NewValue, h.ChangedById,
                h.ChangedById is { } userId ? names.GetValueOrDefault(userId, UnknownName) : null,
                h.ChangedAtUtc))
            .ToList();

        return Result<IReadOnlyList<IncidentHistoryDto>>.Success(history);
    }

    private static void ValidateFields(ValidationErrors errors, string? title, string? description, Priority? priority)
    {
        errors.Required("title", title, Incident.TitleMaxLength);
        errors.Required("description", description, Incident.DescriptionMaxLength);
        if (priority is null) errors.Add("priority", "priority is required.");
    }

    private async Task ValidateReferencesAsync(ValidationErrors errors, Guid categoryId, Guid serviceId, CancellationToken ct)
    {
        if (!await catalog.CategoryExistsAsync(categoryId, ct)) errors.Add("categoryId", "Category does not exist.");
        if (!await catalog.ServiceExistsAsync(serviceId, ct)) errors.Add("serviceId", "Service does not exist.");
    }

    /// <summary>
    /// Checks every given user id with one call to the Users service. Null ids are optional and skipped.
    /// Returns the display names of the users that exist.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, string>> ValidateUsersAsync(
        ValidationErrors errors, CancellationToken ct, params (string Field, Guid? UserId, string Message)[] checks)
    {
        var ids = checks.Where(c => c.UserId is not null).Select(c => c.UserId!.Value).Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<Guid, string>();

        var found = await users.GetDisplayNamesAsync(ids, ct);
        foreach (var (field, userId, message) in checks)
        {
            if (userId is { } value && !found.ContainsKey(value)) errors.Add(field, message);
        }
        return found;
    }

    private void AddHistory(Guid incidentId, string field, string? oldValue, string? newValue, Guid? actorUserId, DateTime now) =>
        db.IncidentHistory.Add(new IncidentHistory
        {
            IncidentId = incidentId,
            FieldName = field,
            OldValue = oldValue,
            NewValue = newValue,
            ChangedById = actorUserId,
            ChangedAtUtc = now
        });

    /// <summary>
    /// Single SaveChanges = one transaction for the incident change, its history rows and the outbox
    /// messages for its integration events.
    /// </summary>
    private async Task<Result<T>?> SaveAsync<T>(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Result<T>.Conflict("A record with the same unique value already exists.");
        }
    }

    private static Result<T> IncidentNotFound<T>(Guid id) => Result<T>.NotFound($"Incident {id} was not found.");

    private sealed record IncidentRow(
        Guid Id, string IncidentNumber, string Title, string Description, Priority Priority, Status Status,
        Guid CategoryId, Guid ServiceId, Guid ReporterId, Guid? AssigneeId,
        DateTime CreatedAtUtc, DateTime UpdatedAtUtc, DateTime? ResolvedAtUtc, DateTime? ClosedAtUtc);
}
