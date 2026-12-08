using System.ComponentModel.DataAnnotations;

namespace TaskManagementApi.Configuration
{
    public class DatabaseOptions
    {
        public const string SectionName = "ConnectionStrings";

        [Required(ErrorMessage = "ConnectionStrings:AppDbConnection is missing")]
        public string AppDbConnection { get; init; } = "";
    }
}
