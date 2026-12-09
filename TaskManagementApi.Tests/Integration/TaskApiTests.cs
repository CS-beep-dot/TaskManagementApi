using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TaskManagementApi.Application.DTOs;
using TaskManagementApi.Domain.Entities;

namespace TaskManagementApi.Tests.Integration
{
    public class TaskApiTests : IClassFixture<ApiFactory>
    {

        private readonly HttpClient _client;

        // DELETE requires Manager or Admin (CanDeleteTasks). The default client is Manager;
        // the DELETE tests use this Admin token so the Admin path is covered too.
        private readonly AuthenticationHeaderValue _adminAuth;

        public TaskApiTests(ApiFactory factory)
        {
            _client = factory.CreateClient();

            var token = TestTokens.Create(factory, userId: 1, role: "Manager");
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            _adminAuth = new AuthenticationHeaderValue("Bearer", TestTokens.Create(factory, userId: 1, role: "Admin"));
        }

        private Task<HttpResponseMessage> DeleteAsAdminAsync(string url)
        {
            var request = new HttpRequestMessage(HttpMethod.Delete, url);
            request.Headers.Authorization = _adminAuth;
            return _client.SendAsync(request);
        }

        //helper static
        private static object ValidBody(string title = "Test task", int projectId = 1, TaskPriority priority = TaskPriority.Medium, DateTime? date = null) => new
        {
            title,
            description = "Test description",
            priority,
            dueDate = date ?? new DateTime(2030, 1, 1),
            projectId
        };

        private async Task<TaskResponseDto> CreateTaskAsync(string title = "Test task", TaskPriority priority = TaskPriority.Medium, DateTime? date = null)
        {
            var post = await _client.PostAsJsonAsync("/api/tasks", ValidBody(title, priority: priority, date: date));

            Assert.True(post.StatusCode == HttpStatusCode.Created,
                $"POST returned {(int)post.StatusCode}: {await post.Content.ReadAsStringAsync()}");

            var created = await post.Content.ReadFromJsonAsync<TaskResponseDto>();
            Assert.NotNull(created);
            return created;
        }

        private async Task MoveStatusAsync(int taskId, params TaskItemStatus[] steps)
        {
            foreach (var step in steps)
            {
                var res = await _client.PatchAsJsonAsync($"/api/tasks/{taskId}/status", new { status = step.ToString() });

                Assert.True(res.StatusCode == HttpStatusCode.OK,
                    $"PATCH to {step} returned {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
            }
        }

        // Tests

        [Fact]
        public async Task GetTasks_ReturnsOk()
        {
            var response = await _client.GetAsync("/api/tasks");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task PostTask_ValidBody_ReturnsCreatedAndTaskCanBeFetched()
        {
            var post = await _client.PostAsJsonAsync("/api/tasks", ValidBody());

            Assert.Equal(HttpStatusCode.Created, post.StatusCode);
            Assert.NotNull(post.Headers.Location);

            var created = await post.Content.ReadFromJsonAsync<TaskResponseDto>();
            Assert.NotNull(created);

            var get = await _client.GetAsync(post.Headers.Location);
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);

            var fetched = await get.Content.ReadFromJsonAsync<TaskResponseDto>();
            Assert.NotNull(fetched);
            Assert.Equal(created.Id, fetched.Id);
        }


        [Theory]
        [InlineData("", 1)]
        [InlineData("   ", 1)]
        [InlineData("Valid", 999)]
        public async Task PostTask_InvalidBody_ReturnsBadRequest(string title, int projectId)
        {
            var response = await _client.PostAsJsonAsync("/api/tasks", ValidBody(title, projectId));

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest,
                $"Expected 400 but got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        [Theory]
        [InlineData("GET")]
        [InlineData("PUT")]
        [InlineData("DELETE")]
        public async Task UnknownId_ReturnsNotFound(string method)
        {
            var request = new HttpRequestMessage(new HttpMethod(method), "/api/tasks/999999");

            if (method == "PUT")
                request.Content = JsonContent.Create(ValidBody());

            if (method == "DELETE")
                request.Headers.Authorization = _adminAuth;

            var response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task DeleteTask_Existing_ReturnsNoContentAndTaskIsGone()
        {
            var created = await CreateTaskAsync();

            var delete = await DeleteAsAdminAsync($"/api/tasks/{created.Id}");
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

            var get = await _client.GetAsync($"/api/tasks/{created.Id}");
            Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        }

        [Fact]
        public async Task PutTask_Existing_ReturnsOkAndChangesAreSaved()
        {
            var created = await CreateTaskAsync();

            var put = await _client.PutAsJsonAsync($"/api/tasks/{created.Id}", ValidBody("New title"));
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);

            var get = await _client.GetAsync($"/api/tasks/{created.Id}");
            Assert.Equal (HttpStatusCode.OK, get.StatusCode);

            var fetched = await get.Content.ReadFromJsonAsync<TaskResponseDto>();
            Assert.NotNull(fetched);
            Assert.Equal("New title", fetched.Title);
        }

        [Fact]
        public async Task PostTask_MissingDueDate_ReturnsBadRequest()
        {
            var body = new
            {
                title = "No due date",
                description = "Test",
                priority = 1,
                projectId = 1
                //due date not sent
            };

            var response = await _client.PostAsJsonAsync("/api/tasks", body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetTasks_PageSizeOver100_IsCappedAt100()
        {
            var response = await _client.GetAsync("/api/tasks?pageSize=1000");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var page = await response.Content.ReadFromJsonAsync<PagedResult<TaskResponseDto>>();
            Assert.NotNull(page);
            Assert.Equal(100, page.PageSize);
        }

        [Fact]
        public async Task GetTasks_StatusFilter_ReturnsOnlyMatchingTasks()
        {
            var created = await CreateTaskAsync("Completed one");
            await MoveStatusAsync(created.Id, TaskItemStatus.InProgress, TaskItemStatus.Completed);

            var response = await _client.GetAsync("/api/tasks?status=Completed&pageSize=100");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var page = await response.Content.ReadFromJsonAsync<PagedResult<TaskResponseDto>>();
            Assert.NotNull(page);
            Assert.All(page.Items, item => Assert.Equal(TaskItemStatus.Completed, item.Status));
            Assert.Contains(page.Items, item => item.Id == created.Id);
        }

        // ---------- TASK-08: search, sorting, paging ----------

        // Every test tags its tasks with a unique value and searches by it,
        // so tasks created by other tests in the shared database are never counted.
        private static string NewTag() => Guid.NewGuid().ToString("N");

        private async Task<PagedResult<TaskResponseDto>> GetPageAsync(string url)
        {
            var response = await _client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var page = await response.Content.ReadFromJsonAsync<PagedResult<TaskResponseDto>>();
            Assert.NotNull(page);
            return page;
        }

        //-------total count

        [Fact]
        public async Task GetTasks_TotalCount_CountsAllMatches_NotOnlyCurrentPage()
        {
            var tag = NewTag();
            for (int i = 0; i < 3; i++)
                await CreateTaskAsync($"{tag} {i}");

            var page = await GetPageAsync($"/api/tasks?search={tag}&pageSize=2");

            Assert.Equal(2, page.Items.Count);
            Assert.Equal(3, page.TotalCount);
        }

        //-------ordering

        [Theory]
        [InlineData("dueDate", false)]
        [InlineData("-dueDate", true)]
        public async Task GetTasks_SortByDueDate_ReturnsTasksInDateOrder(string sort, bool descending)
        {
            var tag = NewTag();
            // created out of order, so sorting by Id would fail this test
            await CreateTaskAsync($"{tag} 2032", date: new DateTime(2032, 1, 1));
            await CreateTaskAsync($"{tag} 2030", date: new DateTime(2030, 1, 1));
            await CreateTaskAsync($"{tag} 2031", date: new DateTime(2031, 1, 1));

            var page = await GetPageAsync($"/api/tasks?search={tag}&sort={sort}");

            var dates = page.Items.Select(i => i.DueDate).ToList();
            var expected = descending ? dates.OrderByDescending(d => d).ToList() : dates.OrderBy(d => d).ToList();

            Assert.Equal(3, dates.Count);
            Assert.Equal(expected, dates);
        }

        [Fact]
        public async Task GetTasks_SameDueDate_IsOrderedById()
        {
            var tag = NewTag();
            var date = new DateTime(2031, 6, 1);
            var first = await CreateTaskAsync($"{tag} 1", date: date);
            var second = await CreateTaskAsync($"{tag} 2", date: date);
            var third = await CreateTaskAsync($"{tag} 3", date: date);

            var page = await GetPageAsync($"/api/tasks?search={tag}&sort=dueDate");

            Assert.Equal(new[] { first.Id, second.Id, third.Id }, page.Items.Select(i => i.Id));
        }

        //-------boundaries

        [Fact]
        public async Task GetTasks_PageBeyondEnd_ReturnsEmptyItemsWithCorrectTotal()
        {
            var tag = NewTag();
            await CreateTaskAsync($"{tag} 1");
            await CreateTaskAsync($"{tag} 2");

            var page = await GetPageAsync($"/api/tasks?search={tag}&page=9999");

            Assert.Empty(page.Items);
            Assert.Equal(9999, page.Page);
            Assert.Equal(2, page.TotalCount); // client still knows how many exist
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public async Task GetTasks_PageBelowOne_IsTreatedAsPageOne(int requestedPage)
        {
            var tag = NewTag();
            await CreateTaskAsync($"{tag} 1");

            var page = await GetPageAsync($"/api/tasks?search={tag}&page={requestedPage}");

            Assert.Equal(1, page.Page);
            Assert.Single(page.Items);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task GetTasks_PageSizeBelowOne_FallsBackToDefault(int requestedSize)
        {
            var page = await GetPageAsync($"/api/tasks?pageSize={requestedSize}");

            Assert.Equal(20, page.PageSize);
        }

        //-------combined filters

        [Fact]
        public async Task GetTasks_CombinedFilters_ReturnOnlyTasksMatchingAll()
        {
            var tag = NewTag();
            // match: tag + InProgress + High
            var match = await CreateTaskAsync($"{tag} match", priority: TaskPriority.High);
            await MoveStatusAsync(match.Id, TaskItemStatus.InProgress);

            // near misses: each one is wrong on exactly one filter
            await CreateTaskAsync($"{tag} wrong status", priority: TaskPriority.High);

            var wrongPriority = await CreateTaskAsync($"{tag} wrong priority",priority: TaskPriority.Low);
            await MoveStatusAsync(wrongPriority.Id, TaskItemStatus.InProgress);

            var noTag = await CreateTaskAsync("no tag", priority: TaskPriority.High);
            await MoveStatusAsync(noTag.Id, TaskItemStatus.InProgress);

            var page = await GetPageAsync($"/api/tasks?search={tag}&status=InProgress&priority=High");

            var only = Assert.Single(page.Items);
            Assert.Equal(match.Id, only.Id);
            Assert.Equal(1, page.TotalCount);
        }
    }
}
