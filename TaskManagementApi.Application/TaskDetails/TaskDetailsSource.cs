using System.Text.Json.Serialization;

namespace TaskManagementApi.Application.TaskDetails
{
    // Sent as text ("TaskComment"), not as a number, so the client can read FailedSources.
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum TaskDetailsSource
    {
        TimeSummary,
        TaskComment,
        UserProfile
    }
}
