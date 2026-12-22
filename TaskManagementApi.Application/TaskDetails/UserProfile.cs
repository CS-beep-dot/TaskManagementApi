namespace TaskManagementApi.Application.TaskDetails
{
    public record UserProfile(
        int UserId,
        string Name,
        string Email,
        string Team
        );
}
