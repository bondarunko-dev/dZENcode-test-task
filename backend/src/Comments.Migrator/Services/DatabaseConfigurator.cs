using Comments.Infrastructure.Persistence;
using Comments.Migrator.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Comments.Migrator.Services;

public sealed class DatabaseConfigurator(
    CommentsDbContext dbContext,
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseConfigurator> logger)
{
    public async Task ConfigureAsync(
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;

        if (!settings.ConfigureRecoveryModel)
        {
            logger.LogInformation(
                "Database recovery model configuration is disabled.");

            return;
        }

        if (settings.UseSimpleRecoveryModel)
        {
            logger.LogInformation(
                "Configuring SIMPLE recovery model.");

            await dbContext.Database.ExecuteSqlRawAsync(
                "ALTER DATABASE CURRENT SET RECOVERY SIMPLE;",
                cancellationToken);
        }
        else
        {
            logger.LogInformation(
                "Configuring FULL recovery model.");

            await dbContext.Database.ExecuteSqlRawAsync(
                "ALTER DATABASE CURRENT SET RECOVERY FULL;",
                cancellationToken);
        }

        logger.LogInformation(
            "Database recovery model configured successfully.");
    }
}
