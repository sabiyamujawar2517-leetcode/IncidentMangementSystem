namespace IncidentAgent.Notifications.Senders;

public record Recipient(Guid UserId, string Email, string DisplayName);

/// <summary>Delivers a notification. Swap the implementation for email, Teams, Slack, etc.</summary>
public interface INotificationSender
{
    Task SendAsync(Recipient recipient, string subject, string body, CancellationToken ct);
}

/// <summary>Development sender: writes the notification to the log (and so to the OpenTelemetry dashboard).</summary>
public sealed class LoggingNotificationSender(ILogger<LoggingNotificationSender> logger) : INotificationSender
{
    public Task SendAsync(Recipient recipient, string subject, string body, CancellationToken ct)
    {
        logger.LogInformation("Notification to {DisplayName} <{Email}>: {Subject} | {Body}",
            recipient.DisplayName, recipient.Email, subject, body);
        return Task.CompletedTask;
    }
}
