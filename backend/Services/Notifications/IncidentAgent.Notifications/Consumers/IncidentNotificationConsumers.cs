using IncidentAgent.Contracts.Incidents;
using IncidentAgent.Notifications.Senders;
using MassTransit;

namespace IncidentAgent.Notifications.Consumers;

// Each consumer gets its own RabbitMQ queue (kebab-case of the class name). Failed messages are
// retried (see Program.cs) and then moved to the queue's "_error" queue.

/// <summary>Tells the reporter their incident was logged.</summary>
public sealed class IncidentCreatedConsumer(UsersClient users, INotificationSender sender) : IConsumer<IncidentCreated>
{
    public async Task Consume(ConsumeContext<IncidentCreated> context)
    {
        var e = context.Message;
        if (await users.FindAsync(e.ReporterId, context.CancellationToken) is not { } reporter) return;

        await sender.SendAsync(reporter, $"{e.IncidentNumber} created",
            $"Your incident \"{e.Title}\" was logged with priority {e.Priority}.", context.CancellationToken);
    }
}

/// <summary>Tells the new assignee they have an incident.</summary>
public sealed class IncidentAssignedConsumer(UsersClient users, INotificationSender sender) : IConsumer<IncidentAssigned>
{
    public async Task Consume(ConsumeContext<IncidentAssigned> context)
    {
        var e = context.Message;
        if (await users.FindAsync(e.AssigneeId, context.CancellationToken) is not { } assignee) return;

        await sender.SendAsync(assignee, $"{e.IncidentNumber} assigned to you",
            $"You are now the assignee of \"{e.Title}\".", context.CancellationToken);
    }
}

/// <summary>Tells the reporter when their incident's status changes, unless they made the change themselves.</summary>
public sealed class IncidentStatusChangedConsumer(UsersClient users, INotificationSender sender) : IConsumer<IncidentStatusChanged>
{
    public async Task Consume(ConsumeContext<IncidentStatusChanged> context)
    {
        var e = context.Message;
        if (e.ActorUserId == e.ReporterId) return;
        if (await users.FindAsync(e.ReporterId, context.CancellationToken) is not { } reporter) return;

        await sender.SendAsync(reporter, $"{e.IncidentNumber} is now {e.NewStatus}",
            $"\"{e.Title}\" moved from {e.OldStatus} to {e.NewStatus}.", context.CancellationToken);
    }
}
