using Comments.Infrastructure.Persistence.Outbox;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Comments.Infrastructure.Messaging.RabbitMq;
using Comments.Application.Attachments.Processing;
using Comments.Infrastructure.Attachments.Processing;
using Comments.Application;
using Comments.Infrastructure;
using Comments.Infrastructure.Storage.S3;
using Comments.Worker;

var builder = Host.CreateApplicationBuilder(args);

// Application and infrastructure services.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddRabbitMqInfrastructure(builder.Configuration);
builder.Services.AddS3Infrastructure(builder.Configuration);

// Background services.
builder.Services.AddImageProcessing(builder.Configuration);
builder.Services.AddScoped<AttachmentProcessingHandler>();
builder.Services.AddHostedService<Worker>();
builder.Services.TryAddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<OutboxProcessor>();
builder.Services.AddHostedService<OutboxWorker>();

var host = builder.Build();

host.Run();
