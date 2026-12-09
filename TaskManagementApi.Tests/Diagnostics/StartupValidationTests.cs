using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;

namespace TaskManagementApi.Tests.Diagnostics
{
    public class StartupValidationTests
    {
        [Fact]
        public void Startup_EmptyConnectionString_Throws()
        {
            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseSetting("Jwt:Issuer", "TestIssuer");
                    builder.UseSetting("Jwt:Audience", "TestAudience");
                    builder.UseSetting("Jwt:SigningKey", "test-only-signing-key-at-least-32-characters!!");

                    builder.UseSetting("ConnectionStrings:AppDbConnection", "");
                });

            var expr = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

            Assert.Contains("AppDbConnection", expr.Message);
        }

        [Fact]
        public void Startup_ShortSigningKey_Throws()
        {
            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseSetting("Jwt:Issuer", "TestIssuer");
                    builder.UseSetting("Jwt:Audience", "TestAudience");
                    builder.UseSetting("Jwt:SigningKey", "shortKey");

                    builder.UseSetting("ConnectionStrings:AppDbConnection",
                        "Server=(localdb)\\mssqllocaldb;Database=Task_ApiTest;Trusted_Connection=True;TrustServerCertificate=True");
                });

            var expr = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

            Assert.Contains("Jwt:SigningKey", expr.Message);
        }
    }
}
