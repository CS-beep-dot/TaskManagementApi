using System.ComponentModel.DataAnnotations;

namespace TaskManagementApi.Configuration
{
    public class NotificationOptions
    {
        public const string SectionName = "Notification";
        [Url]
        [Required]
        public string? BaseUrl { get; init; }
        [Range(1,30)]
        public int TimeoutSeconds { get; init; }
    }
}
