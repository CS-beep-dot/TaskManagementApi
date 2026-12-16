using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Json;
using TaskManagementApi.Application.Notifications;

namespace TaskManagementApi.Infrastructure.Notification
{
    public class HttpNotificationService : INotificationService
    {
        private readonly HttpClient _httpClient;

        private readonly ILogger<HttpNotificationService> _logger;

        public HttpNotificationService(HttpClient httpClient, ILogger<HttpNotificationService> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public async Task<NotificationResult> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken)
        {
            try
            {
                using var response = await _httpClient.PostAsJsonAsync("notifications", message, cancellationToken);

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    _logger.LogWarning("Too Many requests for task {TaskId} was sent", message.TaskId);
                    return new NotificationResult(NotificationOutcome.RateLimited, "Provider returned 429 after retries");
                }

                if (response.IsSuccessStatusCode)
                {
                    return new NotificationResult(NotificationOutcome.Sent);
                }

                return new NotificationResult(
                    NotificationOutcome.ProviderError,
                     $"Provider returned {(int)response.StatusCode}"
                    );
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Notification {EventType} for task {TaskId} timed out",
                    message.EventType, message.TaskId);
                return new NotificationResult(NotificationOutcome.TimedOut, "Notification timed out");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogInformation("Notification {EventType} for task {TaskId} was cancelled", message.EventType, message.TaskId);
                return new NotificationResult(NotificationOutcome.Cancelled, "Notification cancelled");
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Notification for task {TaskId} did not reach the provider", message.TaskId);
                return new NotificationResult(NotificationOutcome.ProviderError, "Notification Provider error");
            }
        }
    }
}
