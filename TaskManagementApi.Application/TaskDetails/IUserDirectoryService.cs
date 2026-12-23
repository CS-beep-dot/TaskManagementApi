namespace TaskManagementApi.Application.TaskDetails
{
    public interface IUserDirectoryService
    {
        Task<UserProfile> GetUserAsync(int userId, CancellationToken ct);
    }
}
