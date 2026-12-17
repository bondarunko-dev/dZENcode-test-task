using Comments.Application;
using Comments.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Application and infrastructure services.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// API services.
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.MapHealthChecks("/health/live");

app.Run();
