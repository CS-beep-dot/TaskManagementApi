using System.Net;
using System.Net.Http.Json;
using TaskManagementApi.Application.DTOs;
using TaskManagementApi.Domain.Entities;

namespace TaskManagementApi.Tests.Common
{
    // Shared HTTP steps for task tests. Every method takes the client,
    // so it works with the normal app and with a customised one (e.g. FakeTimeProvider).
    public static class TestHelpers
    {
        public static async Task<TaskResponseDto> CreateTaskAsync(HttpClient client, string title = "Test task")
        {
            var response = await client.PostAsJsonAsync("/api/tasks", new
            {
                title,
                description = "Test description",
                priority = TaskPriority.Medium,
                dueDate = new DateTime(2030, 1, 1),
                projectId = 1
            });

            Assert.True(response.StatusCode == HttpStatusCode.Created,
                $"POST returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

            var created = await response.Content.ReadFromJsonAsync<TaskResponseDto>();
            Assert.NotNull(created);
            return created;
        }

        public static Task<HttpResponseMessage> PatchStatusAsync(HttpClient client, int taskId, TaskItemStatus status) =>
            client.PatchAsJsonAsync($"/api/tasks/{taskId}/status", new { status = status.ToString() });

        public static async Task<TaskResponseDto> ChangeStatusAsync(HttpClient client, int taskId, TaskItemStatus status)
        {
            var response = await PatchStatusAsync(client, taskId, status);

            Assert.True(response.StatusCode == HttpStatusCode.OK,
                $"PATCH to {status} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

            var updated = await response.Content.ReadFromJsonAsync<TaskResponseDto>();
            Assert.NotNull(updated);
            return updated;
        }
        public static async Task<TaskResponseDto?> MoveStatusAsync(HttpClient client, int taskId, params TaskItemStatus[] steps)
        {
            TaskResponseDto? last = null;
            foreach (var step in steps)
                last = await ChangeStatusAsync(client, taskId, step);
            return last;
        }
    }
}
