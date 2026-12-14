using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using TaskManagementApi.Application.Notifications;
using TaskManagementApi.Infrastructure.Persistence;

namespace TaskManagementApi.Tests.Common
{
    public class ApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"TaskApi_Test_{Guid.NewGuid():N}";

        public FakeNotificationService Notifications { get; } = new();

        private string ConnectionString =>
            $"Server=(localdb)\\mssqllocaldb;Database={_dbName};Trusted_Connection=True;TrustServerCertificate=True";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Jwt:Issuer", "TestIssuer");
            builder.UseSetting("Jwt:Audience", "TestAudience");
            builder.UseSetting("Jwt:SigningKey", "test-only-signing-key-at-least-32-characters!!");
            builder.UseSetting("Notification:BaseUrl", "http://localhost/mock/");
            builder.UseSetting("Notification:TimeoutSeconds", "5");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                services.AddDbContext<AppDbContext>(o => o.UseSqlServer(ConnectionString));

                services.RemoveAll<INotificationService>();
                services.AddSingleton<INotificationService>(Notifications);
            });
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            var host = base.CreateHost(builder);
            using var scope = host.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
            return host;
        }

        public override async ValueTask DisposeAsync()
        {
            using (var scope = Services.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
            }
            await base.DisposeAsync();
        }
    }
}
