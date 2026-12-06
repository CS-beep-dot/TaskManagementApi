using System.ComponentModel.DataAnnotations;

namespace TaskManagementApi.Configuration
{
    public class JwtOptions
    {
        public const string SectionName = "Jwt";
        [Required]
        public string? Issuer { get; init; } = "";
        [Required]
        public string? Audience { get; init; } = "";
        [Range(1, 120)]
        public double LifetimeMinutes { get; init; } 

        [Required(ErrorMessage = "Jwt:SigningKey is missing. Set it with dotnet user-secrets.")]
        [MinLength(32, ErrorMessage = "Jwt:SigningKey must be at least 32 characters.")]
        public string? SigningKey { get; init; } = "";

    }
}
