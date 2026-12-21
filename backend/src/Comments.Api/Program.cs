using Comments.Api.GraphQL;
using Comments.Api.Realtime;
using Comments.Infrastructure.Messaging.RabbitMq;
using Comments.Api.Hubs;
using Comments.Api.ExceptionHandling;
using Comments.Api.HealthChecks;
using Comments.Api.Security;
using Comments.Application;
using Comments.Application.Comments.Commands.SubmitComment;
using Comments.Infrastructure;
using Comments.Infrastructure.Redis;
using Comments.Infrastructure.Storage.S3;
using Comments.Infrastructure.Security.Captcha;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Application and infrastructure services.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddRedisInfrastructure(builder.Configuration);
builder.Services.AddCommentCaching();
builder.Services.AddS3Infrastructure(builder.Configuration);
builder.Services.AddRabbitMqInfrastructure(
    builder.Configuration,
    "comments-api");

builder.Services.AddHostedService<RabbitMqNotificationConsumer>();
builder.Services.AddCaptchaInfrastructure();
builder.Services.AddScoped<SubmitCommentHandler>();

// API services.
builder.Services.AddControllers();
builder.Services.AddSignalR();

builder.AddCommentsGraphQL();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddReverseProxyConfiguration(builder.Configuration);
builder.Services.AddApplicationRateLimiting(builder.Configuration);

// Infrastructure readiness checks.
builder.Services.AddHealthChecks()
    .AddCheck<SqlServerHealthCheck>(
        "sqlserver",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["ready"],
        timeout: TimeSpan.FromSeconds(5))
    .AddCheck<RedisHealthCheck>(
        "redis",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["ready"],
        timeout: TimeSpan.FromSeconds(5))
    .AddCheck<S3HealthCheck>(
        "s3",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["ready"],
        timeout: TimeSpan.FromSeconds(5));

var app = builder.Build();

app.UseExceptionHandler();
app.UseMiddleware<TrustedProxyMiddleware>();

app.UseRouting();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.MapCommentsGraphQL();

app.MapHub<CommentsHub>("/hubs/comments");

app.MapHealthChecks(
    "/health/live",
    new HealthCheckOptions
    {
        Predicate = _ => false
    });

app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions
    {
        Predicate = registration =>
            registration.Tags.Contains("ready")
    });

app.Run();
