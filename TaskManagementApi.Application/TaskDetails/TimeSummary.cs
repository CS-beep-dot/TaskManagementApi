namespace TaskManagementApi.Application.TaskDetails
{
    public record TimeSummary(
            decimal TotalHours,
            DateTimeOffset? LastLoggedAt
        );
}
