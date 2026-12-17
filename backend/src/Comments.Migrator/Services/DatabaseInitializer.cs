using Comments.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Comments.Migrator.Services;

public sealed class DatabaseInitializer(
    CommentsDbContext dbContext,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Starting database initialization.");

        var pendingMigrations = (
            await dbContext.Database.GetPendingMigrationsAsync(
                cancellationToken))
            .ToArray();

        if (pendingMigrations.Length == 0)
        {
            logger.LogInformation("No pending database migrations.");
        }
        else
        {
            logger.LogInformation(
                "Found {MigrationCount} pending migrations: {Migrations}",
                pendingMigrations.Length,
                string.Join(", ", pendingMigrations));
        }

        await dbContext.Database.MigrateAsync(cancellationToken);

        logger.LogInformation(
            "Database migrations applied successfully.");

        if (!await dbContext.Database.CanConnectAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "Unable to connect to the database after migration.");
        }

        logger.LogInformation(
            "Database initialization completed successfully.");
    }
}
