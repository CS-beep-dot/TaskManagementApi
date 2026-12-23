using TaskManagementApi.Application.TaskDetails;

namespace TaskManagementApi.Infrastructure.TaskDetails
{
    // Pretends to be a slow external user directory.
    public class FakeUserDirectoryService : IUserDirectoryService
    {
        private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(400);

        public async Task<UserProfile> GetUserAsync(int userId, CancellationToken ct)
        {
            await Task.Delay(Delay, ct);

            return new UserProfile(userId, $"User {userId}", $"user{userId}@example.com", "Backend");
        }
    }
}
