namespace TaskManagementApi.Application.Notifications
{
    public record NotificationResult(NotificationOutcome Outcome, string? ErrorMessage = null)
    {
        public bool IsSuccess => Outcome == NotificationOutcome.Sent;
    }
}
