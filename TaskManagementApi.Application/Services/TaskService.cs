using TaskManagementApi.Application.DTOs;
using TaskManagementApi.Application.Exceptions;
using TaskManagementApi.Domain.Entities;
using TaskManagementApi.Application.Repositories;
using Microsoft.Extensions.Logging;
using TaskManagementApi.Application.Notifications;

namespace TaskManagementApi.Application.Services
{
    public class TaskService : ITaskService
    {

        private readonly ITaskRepository _repo;

        private TimeProvider _timeProvider;

        private readonly ILogger<TaskService> _logger;
        private readonly INotificationService _notification;

        public TaskService(
            ITaskRepository repo,
            TimeProvider timeProvider,
            ILogger<TaskService> logger,
            INotificationService notification)
        {
            _repo = repo;
            _timeProvider = timeProvider;
            _logger = logger;
            _notification = notification;
        }

        //Helper for 
        private async Task EnsureReferencesExistAsync(int projectId)
        {
            if (!await _repo.ProjectExistsAsync(projectId))
                throw new InvalidReferenceException($"Project {projectId} does not exist.");

        }


        public async Task<PagedResult<TaskResponseDto>> GetTasks(
            TaskItemStatus? status = null,
            int? assigneeId = null,
            TaskPriority? priority = null,
            int? projectId = null,
            string? search = null,
            string? sort = null,
            int page = 1,
            int pageSize = 20)
        {

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var (items, total) = await _repo.GetPageAsync(status, assigneeId, priority, projectId, search, sort, page, pageSize);

            return new PagedResult<TaskResponseDto>
            {
                Items = items.Select(ToResponse).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = total
            };
        }

        public async Task<TaskResponseDto?> GetTaskById(int id)
        {
            var task = await _repo.GetByIdAsync(id);

            if (task == null)
                return null;

            return ToResponse(task);
        }
        public async Task<TaskResponseDto?> UpdateTask(int id, UpdateTaskDto taskItem)
        {
            await EnsureReferencesExistAsync(taskItem.ProjectId);

            var task = await _repo.GetByIdForUpdateAsync(id);

            if (task == null)
                return null;

            task.Description = taskItem.Description;
            task.Title = taskItem.Title;
            task.Priority = taskItem.Priority;
            task.DueDate = taskItem.DueDate!.Value;
            task.ProjectId = taskItem.ProjectId;

            await _repo.SaveChangesAsync();
            return ToResponse(task);
        }

        public async Task<TaskResponseDto> CreateTask(CreateTaskDto createTask)
        {
            await EnsureReferencesExistAsync(createTask.ProjectId);
            var task = new TaskItem()
            {
                Title = createTask.Title.Trim(),
                Description = createTask.Description,
                Priority = createTask.Priority,
                DueDate = createTask.DueDate!.Value,
                ProjectId = createTask.ProjectId,
            };
            
            _repo.Add(task);
            await _repo.SaveChangesAsync();

            var message = new NotificationMessage(
                TaskId: task.Id,
                TaskTitle: task.Title,
                OldStatus: null,
                NewStatus: task.Status,
                EventType: NotificationEventType.TaskCreated);

            await NotifyAsync(message);

            _logger.LogInformation("Task {TaskId} created in project {ProjectId} with priority {Priority}",
                task.Id, task.ProjectId, task.Priority);

            return ToResponse(task);
        }

        public async Task<bool> DeleteTask(int id)
        {
            var task = await _repo.GetByIdForUpdateAsync(id);
            
            if ( task == null ) 
                return false;

            _repo.Remove(task);
            await _repo.SaveChangesAsync();

            return true;
        }

        public async Task<TaskResponseDto?> AssignTask(int taskId, int? assigneeId)
        {
            var task = await _repo.GetByIdForUpdateAsync(taskId);

            if (task == null)
                return null;

            if (assigneeId != null && !await _repo.UserExistsAsync(assigneeId.Value))
                throw new InvalidReferenceException($"Employee {assigneeId} does not exist.");

            task.AssigneeId = assigneeId;

            await _repo.SaveChangesAsync();

            return ToResponse(task);
        }

        public async Task<TaskResponseDto?> ChangeTaskStatus(int taskId, TaskItemStatus newStatus)
        {
            var task = await _repo.GetByIdForUpdateAsync(taskId);

            if (task == null)
            {
                _logger.LogWarning("Status change failed: task {TaskId} not found", taskId);
                return null;
            }

            if (!task.CanTransitionTo(newStatus))
                throw new InvalidStatusException($"cannot change {task.Status} to {newStatus}");

            var oldStatus = task.Status;
            task.ChangeStatus(newStatus, _timeProvider.GetUtcNow());

            await _repo.SaveChangesAsync();

            var message = new NotificationMessage(
                TaskId: task.Id,
                TaskTitle: task.Title,
                OldStatus: oldStatus,
                NewStatus: newStatus,
                EventType: NotificationEventType.TaskStatusChanged);

            await NotifyAsync(message);

            _logger.LogInformation("Task {TaskId} status changed from {OldStatus} to {NewStatus}",
                task.Id, oldStatus, newStatus);

            return ToResponse(task);
        }

        //this returns TaskResponseDto for our responses on client's side
        private static TaskResponseDto ToResponse(TaskItem task) => new TaskResponseDto
        {
            Id = task.Id,
            Title = task.Title,
            Description = task.Description,
            Priority = task.Priority,
            DueDate = task.DueDate,
            Status = task.Status,
            CompletedAt = task.CompletedAt,
            ProjectId = task.ProjectId,
            AssigneeId = task.AssigneeId
        };

        private async Task NotifyAsync(NotificationMessage message)
        {
            var result = await _notification.SendNotificationAsync(message, CancellationToken.None);

            if (result.IsSuccess)
            {
                return;
            }

            if (result.Outcome == NotificationOutcome.Cancelled)
            {
                _logger.LogInformation("Notification {EventType} for task {TaskId} was cancelled",
                    message.EventType, message.TaskId);
                return;
            }

            _logger.LogWarning("Notification {EventType} for task {TaskId} failed: {Outcome} {Error}",
                message.EventType, message.TaskId, result.Outcome, result.ErrorMessage);
        }
    }
}
