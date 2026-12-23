using TaskManagementApi.Application.TaskDetails;

namespace TaskManagementApi.Infrastructure.TaskDetails
{
    // Pretends to be a slow external time-tracking system.
    public class FakeTimeTrackingService : ITimeTrackingService
    {
        private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(500);

        public async Task<TimeSummary> GetTimeSummaryAsync(int taskId, CancellationToken ct)
        {
            await Task.Delay(Delay, ct);

            return new TimeSummary(12.5m, new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero));
        }
    }
}
