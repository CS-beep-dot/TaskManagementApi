using System.ComponentModel.DataAnnotations;

namespace TaskManagementApi.Configuration
{
    public class DatabaseOptions
    {
        public const string SectionName = "ConnectionStrings";

        [Required(ErrorMessage = "ConnectionString: AppDbConnection is missing")]
        public string AppDbConnection { get; init; } = "";
    }
}
