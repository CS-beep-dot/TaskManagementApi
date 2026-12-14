using System;
using System.Collections.Generic;
using System.Text;

namespace TaskManagementApi.Application.Notifications
{
    public interface INotificationService
    {
        public Task<NotificationResult> SendNotificationAsync(NotificationMessage message, CancellationToken cancellationToken);
    }
}
