using System;
using System.Collections.Generic;
using System.Text;

namespace TaskManagementApi.Tests.Diagnostics
{
    public class CorrelationIdTests : IClassFixture<ApiFactory>
    {
        private readonly HttpClient _client;
        public CorrelationIdTests(ApiFactory apiFactory) 
        {
            _client = apiFactory.CreateClient();
        }

        [Fact]
        public async Task NoHeader_GeneratesOne()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/tasks");

            var response = await _client.SendAsync(request);

            var correlationId = response.Headers.GetValues("X-Correlation-Id").Single();

            Assert.True(Guid.TryParse(correlationId, out _));
        }

        [Fact]
        public async Task WithHeader_ReusesIt()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/tasks");
            request.Headers.Add("X-Correlation-Id", "abc-123");
            var response = await _client.SendAsync(request);

            var correlationId = response.Headers.GetValues("X-Correlation-Id").Single();

            Assert.Equal("abc-123", correlationId);
        }
    }
}
