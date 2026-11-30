
using System.Text.Json.Serialization;

namespace TaskManagementApi.Domain.Entities
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum TaskItemStatus
    {
        New,
        Pending,
        InProgress,
        Completed
    }
}
