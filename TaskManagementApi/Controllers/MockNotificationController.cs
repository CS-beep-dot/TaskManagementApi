using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TaskManagementApi.Application.Notifications;
using TaskManagementApi.Configuration;

namespace TaskManagementApi.Controllers
{
    [ApiController]
    [Route("/mock/notifications")]
    [AllowAnonymous]
    public class MockNotificationController : ControllerBase
    {

        private readonly IWebHostEnvironment _env;
        private readonly ILogger<MockNotificationController> _logger;
        private readonly NotificationOptions _notificationOptions;


        public MockNotificationController(IWebHostEnvironment env, ILogger<MockNotificationController> logger, IOptions<NotificationOptions> notificationOptions)
        {
            _env = env;
            _logger = logger;
            _notificationOptions = notificationOptions.Value;
        }

        [HttpPost]
        public async Task<IActionResult> ReceieveNotificationAsync(NotificationMessage message, CancellationToken cancellationToken)
        {
            if (!_env.IsDevelopment())
            {
                return NotFound();
            }

            _logger.LogInformation("Mock received {EventType} for task {TaskId}",
                message.EventType, message.TaskId);

            if  (message.TaskTitle.Contains("mock-429"))
            {
                Response.Headers.RetryAfter = "1";
                return StatusCode(StatusCodes.Status429TooManyRequests);
            }

            if (message.TaskTitle.Contains("mock-500"))
            {
                return StatusCode(StatusCodes.Status500InternalServerError);
            }

            if (message.TaskTitle.Contains("mock-slow"))
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(_notificationOptions.TimeoutSeconds + 2), cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    _logger.LogInformation("Mock: client gave up waiting for task {TaskId}", message.TaskId);
                    return new EmptyResult();
                }
            }

            return Ok();
        }
    }
}
