using Comments.Application;
using Comments.Infrastructure;
using Comments.Worker;

var builder = Host.CreateApplicationBuilder(args);

// Application and infrastructure services.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Background services.
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

host.Run();
