
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Polly;
using System.Net;             
using System.Text;
using System.Text.Json.Serialization;
using TaskManagementApi.Application.DTOs;
using TaskManagementApi.Application.Notifications;
using TaskManagementApi.Application.Repositories;
using TaskManagementApi.Application.Services;
using TaskManagementApi.Application.TaskDetails;
using TaskManagementApi.Application.Validators;
using TaskManagementApi.Authorization;
using TaskManagementApi.Configuration;
using TaskManagementApi.ErrorHandling;
using TaskManagementApi.Infrastructure.Notification;
using TaskManagementApi.Infrastructure.Persistence;
using TaskManagementApi.Infrastructure.Repositories;
using TaskManagementApi.Infrastructure.TaskDetails;
using TaskManagementApi.Middlewares;

namespace TaskManagementApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddOptions<JwtOptions>()
                .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

            builder.Services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = jwt.Issuer,
                        ValidateAudience = true,
                        ValidAudience = jwt.Audience,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey!)),
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.FromSeconds(30),
                        NameClaimType = "sub",
                        RoleClaimType = "role"
                    };
                });

            builder.Services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build();

                options.AddPolicy("CanDeleteProjects", p => p.RequireRole("Admin"));
                options.AddPolicy("CanAssignTasks", p => p.RequireRole("Manager", "Admin"));
                options.AddPolicy("CanDeleteTasks", p => p.RequireRole("Manager", "Admin"));
                options.AddPolicy("CanUpdateTasks", p => p.Requirements.Add(new CanUpdateTaskRequirement()));
            });

            // database connection check so it fails at start if something went wrong

            builder.Services.AddOptions<DatabaseOptions>()
                .Bind(builder.Configuration.GetSection(DatabaseOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            builder.Services.AddOptions<NotificationOptions>()
                .Bind(builder.Configuration.GetSection(NotificationOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            builder.Services.AddHttpClient<INotificationService, HttpNotificationService>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<NotificationOptions>>().Value;

                client.BaseAddress = new Uri(options.BaseUrl!);
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            })
            .AddResilienceHandler("notifications", pipeline =>
            {
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                        .HandleResult(response => response.StatusCode == HttpStatusCode.TooManyRequests),
                    MaxRetryAttempts = 2,
                    Delay = TimeSpan.FromSeconds(1),
                    MaxDelay = TimeSpan.FromSeconds(2),
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true
                });
            });

            // Add services to the container.

            builder.Services.AddControllers();

            builder.Services.AddHealthChecks();

            //    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

            //validator registrations
            builder.Services.AddValidatorsFromAssemblyContaining<CreateTaskDtoValidator>();

            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();

            //service registration
            builder.Services.AddSingleton<IAuthorizationHandler, CanUpdateTaskHandler>();
            builder.Services.AddSingleton(TimeProvider.System);

            builder.Services.AddScoped<ITaskService, TaskService>();
            builder.Services.AddScoped<ITaskRepository, EfTaskRepository>();

            builder.Services.AddScoped<IProjectService, ProjectService>();
            builder.Services.AddScoped<IProjectRepository, EfProjectRepository>();

            //task details: three fake external services and the aggregator
            builder.Services.AddSingleton<ICommentService, FakeCommentService>();
            builder.Services.AddSingleton<ITimeTrackingService, FakeTimeTrackingService>();
            builder.Services.AddSingleton<IUserDirectoryService, FakeUserDirectoryService>();
            builder.Services.AddSingleton(new ExternalCallLimiter(maxConcurrentCalls: 10));
            builder.Services.AddScoped<ITaskDetailsService, TaskDetailsService>();

            builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
            {
                var db = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
                options.UseSqlServer(db.AppDbConnection);
            });

            //global handler
            builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
            builder.Services.AddProblemDetails();

            var app = builder.Build();


            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
            }

            app.UseMiddleware<CorrelationIdMiddleware>();

            app.UseExceptionHandler();

            app.UseHttpsRedirection();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapHealthChecks("/health").AllowAnonymous();

            app.MapControllers();

            app.Run();

        }
    }
}
