using TaskManagementApi.Application.TaskDetails;

namespace TaskManagementApi.Infrastructure.TaskDetails
{
    // Pretends to be a slow external comment system.
    public class FakeCommentService : ICommentService
    {
        private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(300);

        public async Task<IReadOnlyList<TaskComment>> GetTaskCommentAsync(int taskId, CancellationToken ct)
        {
            await Task.Delay(Delay, ct);

            return
            [
                new TaskComment(1, "Started working on this.", "Anna Smith", new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero)),
                new TaskComment(2, "Ready for review.", "John Brown", new DateTimeOffset(2026, 12, 2, 14, 30, 0, TimeSpan.Zero))
            ];
        }
    }
}
