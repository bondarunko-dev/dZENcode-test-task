using Comments.Infrastructure;
using Comments.Migrator.Configuration;
using Comments.Migrator.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.Configure<DatabaseOptions>(
    builder.Configuration.GetSection(DatabaseOptions.SectionName));

builder.Services.AddScoped<DatabaseInitializer>();
builder.Services.AddScoped<DatabaseConfigurator>();

using var host = builder.Build();

var logger = host.Services
    .GetRequiredService<ILoggerFactory>()
    .CreateLogger("Comments.Migrator");

try
{
    logger.LogInformation("Database migrator started.");

    await using var scope = host.Services.CreateAsyncScope();

    var initializer = scope.ServiceProvider
        .GetRequiredService<DatabaseInitializer>();

    var configurator = scope.ServiceProvider
        .GetRequiredService<DatabaseConfigurator>();

    await initializer.InitializeAsync();

    await configurator.ConfigureAsync();

    logger.LogInformation(
        "Database migrator completed successfully.");

    return 0;
}
catch (Exception exception)
{
    logger.LogCritical(
        exception,
        "Database migration failed.");

    return 1;
}
