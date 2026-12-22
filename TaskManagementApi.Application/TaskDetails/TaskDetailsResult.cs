using TaskManagementApi.Application.DTOs;

namespace TaskManagementApi.Application.TaskDetails
{
    public record TaskDetailsResult(
            TaskResponseDto Task,
            UserProfile? Assignee,
            IReadOnlyList<TaskComment>? Comments,
            TimeSummary? Time,
            IReadOnlyList<TaskDetailsSource> FailedSources
        );
}
