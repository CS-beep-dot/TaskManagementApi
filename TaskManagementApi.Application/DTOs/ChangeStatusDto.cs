using TaskManagementApi.Domain.Entities;

namespace TaskManagementApi.Application.DTOs
{
    public class ChangeStatusDto
    {
        public TaskItemStatus Status { get; set; }
    }
}
