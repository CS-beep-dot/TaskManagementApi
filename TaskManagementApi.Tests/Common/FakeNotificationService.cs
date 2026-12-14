using System;
using System.Collections.Generic;
using System.Text;
using TaskManagementApi.Application.Notifications;

namespace TaskManagementApi.Tests.Common
{
    public sealed class FakeNotificationService : INotificationService
    {
        public NotificationResult Result { get; set; } = new(NotificationOutcome.Sent);
        public List<NotificationMessage> Sent { get; } = new();

        public Task<NotificationResult> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken)
        {
            Sent.Add(message);
            return Task.FromResult(Result);
        }
    }
}
