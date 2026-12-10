using TaskManagementApi.Domain.Entities;

namespace TaskManagementApi.Application.Notifications
{
    public record NotificationMessage(
        int TaskId,
        string TaskTitle,
        TaskItemStatus? OldStatus,
        TaskItemStatus NewStatus,
        NotificationEventType EventType
        );
}
