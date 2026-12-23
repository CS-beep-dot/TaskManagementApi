using System.Diagnostics;
using Microsoft.Extensions.Logging;
using TaskManagementApi.Application.DTOs;
using TaskManagementApi.Application.Services;
using TaskManagementApi.Application.TaskDetails;
using TaskManagementApi.Domain.Entities;
using Xunit.Abstractions;

namespace TaskManagementApi.Tests.Unit
{
    public class TaskDetailsServiceTests
    {
        private readonly StubTaskService _tasks = new() { Task = new TaskResponseDto { Id = 1, AssigneeId = 2 } };
        private readonly StubExternalServices _external = new();
        private readonly ListLogger _logger = new();
        private readonly ITestOutputHelper _output;

        public TaskDetailsServiceTests(ITestOutputHelper output) => _output = output;

        private TaskDetailsService CreateService(int maxConcurrentCalls = 10) =>
            new(_tasks, _external, _external, _external, new ExternalCallLimiter(maxConcurrentCalls), _logger);

        [Fact]
        public async Task AllServicesSucceed_ReturnsEverything()
        {
            var result = await CreateService().GetTaskDetailsAsync(1, CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal(1, result.Task.Id);
            Assert.Equal(2, result.Assignee!.UserId);
            Assert.Empty(result.Comments!);
            Assert.Equal(3m, result.Time!.TotalHours);
            Assert.Empty(result.FailedSources);
            Assert.Empty(_logger.Entries);
        }

        [Theory]
        [InlineData(TaskDetailsSource.TaskComment)]
        [InlineData(TaskDetailsSource.TimeSummary)]
        [InlineData(TaskDetailsSource.UserProfile)]
        public async Task OneServiceFails_ReturnsTheRestAndLogsWarning(TaskDetailsSource source)
        {
            _external.Failing.Add(source);

            var result = await CreateService().GetTaskDetailsAsync(1, CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal([source], result.FailedSources);
            Assert.Equal(source == TaskDetailsSource.TaskComment, result.Comments is null);
            Assert.Equal(source == TaskDetailsSource.TimeSummary, result.Time is null);
            Assert.Equal(source == TaskDetailsSource.UserProfile, result.Assignee is null);

            var entry = Assert.Single(_logger.Entries);
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.IsType<HttpRequestException>(entry.Exception);
        }

        [Fact]
        public async Task NoAssignee_DoesNotCallUserServiceAndIsNotAFailure()
        {
            _tasks.Task!.AssigneeId = null;

            var result = await CreateService().GetTaskDetailsAsync(1, CancellationToken.None);

            Assert.Null(result!.Assignee);
            Assert.Empty(result.FailedSources);
            Assert.DoesNotContain(TaskDetailsSource.UserProfile, _external.Calls);
        }

        [Fact]
        public async Task TaskMissing_ReturnsNullAndCallsNothing()
        {
            _tasks.Task = null;

            var result = await CreateService().GetTaskDetailsAsync(999, CancellationToken.None);

            Assert.Null(result);
            Assert.Empty(_external.Calls);
        }

        [Fact]
        public async Task Cancelled_StopsEarlyAndIsNotLoggedAsFailure()
        {
            _external.Delay = TimeSpan.FromSeconds(30);
            using var cts = new CancellationTokenSource();
            var stopwatch = Stopwatch.StartNew();

            var call = CreateService().GetTaskDetailsAsync(1, cts.Token);
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
            Assert.Equal(3, _external.Calls.Count);
            Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(10), $"Took {stopwatch.Elapsed}");
            Assert.Empty(_logger.Entries);
        }

        [Fact]
        public async Task Aggregation_IsFasterThanSequentialCalls()
        {
            _external.Delay = TimeSpan.FromMilliseconds(300);

            var stopwatch = Stopwatch.StartNew();
            await _external.GetTaskCommentAsync(1, CancellationToken.None);
            await _external.GetTimeSummaryAsync(1, CancellationToken.None);
            await _external.GetUserAsync(2, CancellationToken.None);
            var sequential = stopwatch.Elapsed;

            stopwatch.Restart();
            await CreateService().GetTaskDetailsAsync(1, CancellationToken.None);
            var parallel = stopwatch.Elapsed;

            _output.WriteLine($"Sequential: {sequential.TotalMilliseconds:F0} ms, WhenAll: {parallel.TotalMilliseconds:F0} ms");
            Assert.True(parallel < sequential * 0.75, $"Sequential {sequential}, WhenAll {parallel}");
        }

        [Theory]
        [InlineData(10, 3)]
        [InlineData(2, 2)]
        [InlineData(1, 1)]
        public async Task Limiter_CapsCallsRunningAtTheSameTime(int limit, int expectedMax)
        {
            _external.Delay = TimeSpan.FromMilliseconds(50);

            await CreateService(limit).GetTaskDetailsAsync(1, CancellationToken.None);

            Assert.Equal(3, _external.Calls.Count);
            Assert.Equal(expectedMax, _external.MaxRunning);
        }

        // Plays all three external services, with a controlled delay and failures.
        private sealed class StubExternalServices : ICommentService, ITimeTrackingService, IUserDirectoryService
        {
            private readonly object _lock = new();
            private int _running;

            public TimeSpan Delay { get; set; } = TimeSpan.Zero;
            public HashSet<TaskDetailsSource> Failing { get; } = [];
            public List<TaskDetailsSource> Calls { get; } = [];
            public int MaxRunning { get; private set; }

            public Task<IReadOnlyList<TaskComment>> GetTaskCommentAsync(int taskId, CancellationToken ct) =>
                RespondAsync<IReadOnlyList<TaskComment>>(TaskDetailsSource.TaskComment, [], ct);

            public Task<TimeSummary> GetTimeSummaryAsync(int taskId, CancellationToken ct) =>
                RespondAsync(TaskDetailsSource.TimeSummary, new TimeSummary(3m, null), ct);

            public Task<UserProfile> GetUserAsync(int userId, CancellationToken ct) =>
                RespondAsync(TaskDetailsSource.UserProfile, new UserProfile(userId, "Test", "test@example.com", "QA"), ct);

            private async Task<T> RespondAsync<T>(TaskDetailsSource source, T data, CancellationToken ct)
            {
                lock (_lock)
                {
                    Calls.Add(source);
                    MaxRunning = Math.Max(MaxRunning, ++_running);
                }

                try
                {
                    await Task.Delay(Delay, ct);
                    if (Failing.Contains(source))
                        throw new HttpRequestException($"{source} is down");
                    return data;
                }
                finally
                {
                    lock (_lock) _running--;
                }
            }
        }

        private sealed class ListLogger : ILogger<TaskDetailsService>
        {
            public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, exception));
        }

        private sealed class StubTaskService : ITaskService
        {
            public TaskResponseDto? Task { get; set; }

            public Task<TaskResponseDto?> GetTaskById(int id) => System.Threading.Tasks.Task.FromResult(Task);

            public Task<PagedResult<TaskResponseDto>> GetTasks(TaskItemStatus? status, int? assigneeId, TaskPriority? priority,
                int? projectId, string? search, string? sort, int page, int pageSize) => throw new NotImplementedException();
            public Task<TaskResponseDto?> UpdateTask(int id, UpdateTaskDto taskItem) => throw new NotImplementedException();
            public Task<TaskResponseDto> CreateTask(CreateTaskDto createTask) => throw new NotImplementedException();
            public Task<TaskResponseDto?> ChangeTaskStatus(int id, TaskItemStatus newStatus) => throw new NotImplementedException();
            public Task<TaskResponseDto?> AssignTask(int id, int? assigneeId) => throw new NotImplementedException();
            public Task<bool> DeleteTask(int id) => throw new NotImplementedException();
        }
    }
}
