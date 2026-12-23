using Microsoft.Extensions.Logging;
using TaskManagementApi.Application.Services;

namespace TaskManagementApi.Application.TaskDetails
{
    // Failure policy: partial result. A failed service is logged and listed in FailedSources,
    // and the rest of the page is still returned.
    public class TaskDetailsService : ITaskDetailsService
    {
        private readonly ITaskService _tasks;
        private readonly ICommentService _comments;
        private readonly ITimeTrackingService _timeTracking;
        private readonly IUserDirectoryService _users;
        private readonly ExternalCallLimiter _limiter;
        private readonly ILogger<TaskDetailsService> _logger;

        public TaskDetailsService(
            ITaskService tasks,
            ICommentService comments,
            ITimeTrackingService timeTracking,
            IUserDirectoryService users,
            ExternalCallLimiter limiter,
            ILogger<TaskDetailsService> logger)
        {
            _tasks = tasks;
            _comments = comments;
            _timeTracking = timeTracking;
            _users = users;
            _limiter = limiter;
            _logger = logger;
        }

        public async Task<TaskDetailsResult?> GetTaskDetailsAsync(int taskId, CancellationToken ct)
        {
            var task = await _tasks.GetTaskById(taskId);

            if (task is null)
                return null;

            // No await here: all calls start now and run at the same time.
            var commentsCall = TryCallAsync(TaskDetailsSource.TaskComment, taskId,
                () => _comments.GetTaskCommentAsync(taskId, ct), ct);

            var timeCall = TryCallAsync(TaskDetailsSource.TimeSummary, taskId,
                () => _timeTracking.GetTimeSummaryAsync(taskId, ct), ct);

            // No assignee is not a failure, so there is nothing to call.
            var assigneeCall = task.AssigneeId is int userId
                ? TryCallAsync(TaskDetailsSource.UserProfile, taskId, () => _users.GetUserAsync(userId, ct), ct)
                : Task.FromResult(new CallResult<UserProfile>(null, Failed: false));

            await Task.WhenAll(commentsCall, timeCall, assigneeCall);

            // The calls are finished, so these awaits return immediately.
            var comments = await commentsCall;
            var time = await timeCall;
            var assignee = await assigneeCall;

            var failedSources = new List<TaskDetailsSource>();
            if (comments.Failed) failedSources.Add(TaskDetailsSource.TaskComment);
            if (time.Failed) failedSources.Add(TaskDetailsSource.TimeSummary);
            if (assignee.Failed) failedSources.Add(TaskDetailsSource.UserProfile);

            return new TaskDetailsResult(task, assignee.Data, comments.Data, time.Data, failedSources);
        }

        // Turns an exception from one service into a "failed" result, so it cannot break the others.
        // When the caller cancelled, the exception is not caught and goes up.
        private async Task<CallResult<T>> TryCallAsync<T>(
            TaskDetailsSource source, int taskId, Func<Task<T>> call, CancellationToken ct) where T : class
        {
            try
            {
                return new CallResult<T>(await _limiter.RunAsync(call, ct), Failed: false);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "{Source} failed for task {TaskId}", source, taskId);
                return new CallResult<T>(null, Failed: true);
            }
        }

        private sealed record CallResult<T>(T? Data, bool Failed) where T : class;
    }
}
