namespace TaskManagementApi.Application.TaskDetails
{
    public interface ICommentService
    {
        Task<IReadOnlyList<TaskComment>> GetTaskCommentAsync(int taskId, CancellationToken ct);
    }
}
