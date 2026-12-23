using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TaskManagementApi.Application.TaskDetails;

namespace TaskManagementApi.Tests.Integration
{
    public class TaskDetailsApiTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;
        private readonly HttpClient _client;

        public TaskDetailsApiTests(ApiFactory factory)
        {
            _factory = factory;
            _client = Authenticate(factory.CreateClient());
        }

        private HttpClient Authenticate(HttpClient client)
        {
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", TestTokens.Create(_factory, userId: 1, role: "Manager"));
            return client;
        }

        [Fact]
        public async Task GetDetails_ExistingTask_Returns200WithAllParts()
        {
            var task = await TestHelpers.CreateTaskAsync(_client);
            var assign = await _client.PutAsJsonAsync($"/api/tasks/{task.Id}/assignee", new { assigneeId = 1 });
            assign.EnsureSuccessStatusCode();

            var details = await _client.GetFromJsonAsync<TaskDetailsResult>($"/api/tasks/{task.Id}/details");

            Assert.Equal(task.Id, details!.Task.Id);
            Assert.Equal(1, details.Assignee!.UserId);
            Assert.Equal(2, details.Comments!.Count);
            Assert.NotNull(details.Time);
            Assert.Empty(details.FailedSources);
        }

        [Fact]
        public async Task GetDetails_CommentServiceDown_Returns200WithFailedSourceAsText()
        {
            using var app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(
                s => s.AddSingleton<ICommentService, BrokenCommentService>()));
            var client = Authenticate(app.CreateClient());
            var task = await TestHelpers.CreateTaskAsync(client);

            var response = await client.GetAsync($"/api/tasks/{task.Id}/details");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadAsStringAsync();
            Assert.Contains("\"comments\":null", json);
            Assert.Contains("\"failedSources\":[\"TaskComment\"]", json);
        }

        [Fact]
        public async Task GetDetails_UnknownTask_Returns404()
        {
            var response = await _client.GetAsync("/api/tasks/999999/details");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        private sealed class BrokenCommentService : ICommentService
        {
            public Task<IReadOnlyList<TaskComment>> GetTaskCommentAsync(int taskId, CancellationToken ct) =>
                throw new HttpRequestException("Comment service is down");
        }
    }
}
