using TaskManagementApi.Domain.Entities;

namespace TaskManagementApi.Tests.Unit
{
    public class TaskItemStatusTest
    {
        private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        // ---------- helper ----------
        private static TaskItem TaskIn(TaskItemStatus status)
        {
            var task = new TaskItem();

            TaskItemStatus[] path = status switch
            {
                TaskItemStatus.New => [],
                TaskItemStatus.InProgress => [TaskItemStatus.InProgress],
                TaskItemStatus.Blocked => [TaskItemStatus.InProgress, TaskItemStatus.Blocked],
                TaskItemStatus.Completed => [TaskItemStatus.InProgress, TaskItemStatus.Completed],
                _ => throw new ArgumentOutOfRangeException(nameof(status))
            };

            foreach (var step in path)
                task.ChangeStatus(step, Now);

            return task;
        }

        [Fact]
        public void NewTask_StartsAsNew_WithoutCompletedAt()
        {
            var task = new TaskItem();

            Assert.Equal(TaskItemStatus.New, task.Status);
            Assert.Null(task.CompletedAt);
        }

        // ---------- allowed transitions

        [Theory]
        [InlineData(TaskItemStatus.New, TaskItemStatus.InProgress)]
        [InlineData(TaskItemStatus.InProgress, TaskItemStatus.Blocked)]
        [InlineData(TaskItemStatus.InProgress, TaskItemStatus.Completed)]
        [InlineData(TaskItemStatus.Blocked, TaskItemStatus.InProgress)]
        public void ChangeStatus_AllowedTransition_ChangesStatus(TaskItemStatus from, TaskItemStatus to)
        {
            var task = TaskIn(from);

            task.ChangeStatus(to, Now);

            Assert.Equal(to, task.Status);
        }

        // ---------------- denied transitions

        [Theory]
        [InlineData(TaskItemStatus.New, TaskItemStatus.New)]
        [InlineData(TaskItemStatus.New, TaskItemStatus.Blocked)]
        [InlineData(TaskItemStatus.New, TaskItemStatus.Completed)]
        [InlineData(TaskItemStatus.InProgress, TaskItemStatus.New)]
        [InlineData(TaskItemStatus.InProgress, TaskItemStatus.InProgress)]
        [InlineData(TaskItemStatus.Blocked, TaskItemStatus.New)]
        [InlineData(TaskItemStatus.Blocked, TaskItemStatus.Blocked)]
        [InlineData(TaskItemStatus.Blocked, TaskItemStatus.Completed)]
        [InlineData(TaskItemStatus.Completed, TaskItemStatus.New)]
        [InlineData(TaskItemStatus.Completed, TaskItemStatus.InProgress)]
        [InlineData(TaskItemStatus.Completed, TaskItemStatus.Blocked)]
        [InlineData(TaskItemStatus.Completed, TaskItemStatus.Completed)]
        public void ChangeStatus_DeniedTransition_ThrowsAndKeepsStatus(TaskItemStatus from, TaskItemStatus to)
        {
            var task = TaskIn(from);

            Assert.False(task.CanTransitionTo(to));
            Assert.Throws<ArgumentException>(() => task.ChangeStatus(to, Now));
            Assert.Equal(from, task.Status);
        }

        // ------------ completion timestamp

        [Fact]
        public void ChangeStatus_ToCompleted_SetsCompletedAtToGivenTime()
        {
            var task = TaskIn(TaskItemStatus.InProgress);
            var completedTime = new DateTimeOffset(2026, 5, 20, 8, 0, 0, TimeSpan.Zero);

            task.ChangeStatus(TaskItemStatus.Completed, completedTime);

            Assert.Equal(completedTime, task.CompletedAt);
        }

        [Theory]
        [InlineData(TaskItemStatus.InProgress)]
        [InlineData(TaskItemStatus.Blocked)]
        public void ChangeStatus_NotCompleted_LeavesCompletedAtNull(TaskItemStatus status)
        {
            var task = TaskIn(status);

            Assert.Null(task.CompletedAt);
        }
    }
}
