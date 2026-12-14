using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using TaskManagementApi.Application.Exceptions;
using TaskManagementApi.Application.Repositories;
using TaskManagementApi.Application.Services;
using TaskManagementApi.Domain.Entities;

namespace TaskManagementApi.Tests.Unit
{
    public class TaskServiceStatusTests
    {
        private static readonly DateTimeOffset FixedNow = new(2026, 3, 15, 10, 30, 0, TimeSpan.Zero);

        private readonly FakeTaskRepository _repo = new();
        private readonly FakeTimeProvider _time = new(FixedNow);
        private readonly TaskService _service;

        private readonly FakeNotificationService _notificationService = new();

        public TaskServiceStatusTests()
        {
            _service = new TaskService(_repo, _time, NullLogger<TaskService>.Instance, _notificationService);
        }

        [Fact]
        public async Task ChangeTaskStatus_ToCompleted_SetsCompletedAtFromTimeProvider()
        {
            var task = new TaskItem { Id = 1 };
            task.ChangeStatus(TaskItemStatus.InProgress, FixedNow);
            _repo.Task = task;

            var result = await _service.ChangeTaskStatus(1, TaskItemStatus.Completed);

            Assert.NotNull(result);
            Assert.Equal(TaskItemStatus.Completed, result.Status);
            Assert.Equal(FixedNow, result.CompletedAt);
            Assert.True(_repo.Saved);
        }

        [Fact]
        public async Task ChangeTaskStatus_UsesCurrentTimeOfProvider()
        {
            var task = new TaskItem { Id = 1 };
            task.ChangeStatus(TaskItemStatus.InProgress, FixedNow);
            _repo.Task = task;
            _time.Advance(TimeSpan.FromHours(2));

            var result = await _service.ChangeTaskStatus(1, TaskItemStatus.Completed);

            Assert.Equal(FixedNow.AddHours(2), result!.CompletedAt);
        }

        [Fact]
        public async Task ChangeTaskStatus_IllegalTransition_ThrowsAndDoesNotSave()
        {
            _repo.Task = new TaskItem { Id = 1 };

            await Assert.ThrowsAsync<InvalidStatusException>(
                () => _service.ChangeTaskStatus(1, TaskItemStatus.Completed));

            Assert.Equal(TaskItemStatus.New, _repo.Task.Status);
            Assert.Null(_repo.Task.CompletedAt);
            Assert.False(_repo.Saved);
        }

        [Fact]
        public async Task ChangeTaskStatus_UnknownTask_ReturnsNull()
        {
            var result = await _service.ChangeTaskStatus(999, TaskItemStatus.InProgress);

            Assert.Null(result);
            Assert.False(_repo.Saved);
        }

        private sealed class FakeTaskRepository : ITaskRepository
        {
            public TaskItem? Task { get; set; }
            public bool Saved { get; private set; }

            public Task<TaskItem?> GetByIdForUpdateAsync(int id) =>
                System.Threading.Tasks.Task.FromResult(Task?.Id == id ? Task : null);

            public Task SaveChangesAsync()
            {
                Saved = true;
                return System.Threading.Tasks.Task.CompletedTask;
            }

            public Task<TaskItem?> GetByIdAsync(int id) => throw new NotImplementedException();
            public Task<(List<TaskItem> Items, int Total)> GetPageAsync(
                TaskItemStatus? status, int? assigneeId, TaskPriority? priority, int? projectId,
                string? search, string? sort, int page, int pageSize) => throw new NotImplementedException();
            public Task<bool> ProjectExistsAsync(int id) => throw new NotImplementedException();
            public Task<bool> UserExistsAsync(int id) => throw new NotImplementedException();
            public void Add(TaskItem task) => throw new NotImplementedException();
            public void Remove(TaskItem task) => throw new NotImplementedException();
        }
    }
}
