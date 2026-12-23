namespace TaskManagementApi.Application.TaskDetails
{
    public interface ITaskDetailsService
    {
        // Returns null when the task does not exist.
        Task<TaskDetailsResult?> GetTaskDetailsAsync(int taskId, CancellationToken ct);
    }
}
