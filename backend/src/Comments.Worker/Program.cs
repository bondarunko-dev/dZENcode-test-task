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
builder.Services.AddS3Infrastructure(builder.Configuration);

// Background services.
builder.Services.AddImageProcessing(builder.Configuration);
builder.Services.AddScoped<AttachmentProcessingHandler>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

host.Run();
