namespace TaskManagementApi.Application.TaskDetails
{
    public interface ITimeTrackingService
    {
        Task<TimeSummary> GetTimeSummaryAsync(int taskId, CancellationToken ct);
    }
}
