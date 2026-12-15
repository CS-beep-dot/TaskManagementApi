namespace TaskManagementApi.Application.Notifications
{
    public enum NotificationOutcome
    {
        Sent,
        RateLimited,
        ProviderError,
        TimedOut,
        Cancelled
    }
}
