using System.ComponentModel.DataAnnotations;

namespace TaskManagementApi.Domain.Entities
{
    //[Index(nameof(ProjectId))]
    //[Index(nameof(Status))]
    public class TaskItem
    {
        public int Id { get; set; }

        [Required, MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required, MaxLength(800)]
        public string Description { get; set; } = string.Empty;
        public TaskItemStatus Status { get; private set; } = TaskItemStatus.New;
        public DateTimeOffset? CompletedAt { get; private set; }
        public TaskPriority Priority { get; set; }
        public DateTime DueDate { get; set; }


        public int ProjectId { get; set; }             // required
        public Project Project { get; set; } = null!;

        public int? AssigneeId { get; set; }         //optionals
        public User? Assignee { get; set; }

        public void ChangeStatus(TaskItemStatus newStatus, DateTimeOffset timeOfFinishingTask)
        {
            if (!CanTransitionTo(newStatus))
                throw new ArgumentException(nameof(newStatus));

            Status = newStatus;

            if (newStatus == TaskItemStatus.Completed)
            {
                CompletedAt = timeOfFinishingTask;
            }
        }

        public bool CanTransitionTo(TaskItemStatus newStatus) => AllowedTransitions[Status].Contains(newStatus);

        private static readonly Dictionary<TaskItemStatus, TaskItemStatus[]> AllowedTransitions = new()
        {
            [TaskItemStatus.New] = [TaskItemStatus.InProgress],
            [TaskItemStatus.InProgress] = [TaskItemStatus.Pending, TaskItemStatus.Completed],
            [TaskItemStatus.Pending] = [TaskItemStatus.InProgress],
            [TaskItemStatus.Completed] = []
        };
    }
}
