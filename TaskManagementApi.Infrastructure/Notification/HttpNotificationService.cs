using System.Net.Http.Json;
using TaskManagementApi.Application.Notifications;

namespace TaskManagementApi.Infrastructure.Notification
{
    public class HttpNotificationService : INotificationService
    {
        private readonly HttpClient _httpClient;


        public HttpNotificationService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<NotificationResult> SendNotificationAsync(NotificationMessage message)
        {
            var response = await _httpClient.PostAsJsonAsync("notifications", message);

            if (response.IsSuccessStatusCode)
            {
                return new NotificationResult(NotificationOutcome.Sent);
            }

            return new NotificationResult(
                NotificationOutcome.ProviderError,
                 $"Provider returned {(int)response.StatusCode}"
                );
        }
    }
}
