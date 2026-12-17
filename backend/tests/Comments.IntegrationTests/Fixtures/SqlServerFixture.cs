using Comments.Infrastructure.Persistence;
using Docker.DotNet.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Respawn;
using Respawn.Graph;
using Testcontainers.MsSql;

namespace Comments.IntegrationTests.Fixtures;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string DatabaseName =
        "CommentsIntegrationTests";

    private const string SqlServerImage =
        "mcr.microsoft.com/mssql/server:2022-latest@sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff";

    private readonly MsSqlContainer _container =
        new MsSqlBuilder(SqlServerImage)
            .WithPassword("CommentsIntegration2026!")
            .WithEnvironment("MSSQL_PID", "Developer")
            .WithEnvironment("MSSQL_MEMORY_LIMIT_MB", "1536")
            .WithCreateParameterModifier(parameters =>
            {
                parameters.HostConfig ??= new HostConfig();

                parameters.HostConfig.Memory =
                    2560L * 1024 * 1024;
            })
            .WithCleanUp(true)
            .Build();

    private Respawner? _respawner;

    public string ConnectionString =>
        new SqlConnectionStringBuilder(
            _container.GetConnectionString())
        {
            InitialCatalog = DatabaseName
        }.ConnectionString;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var dbContext = CreateDbContext();

        await dbContext.Database.MigrateAsync();

        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        _respawner = await Respawner.CreateAsync(
            connection,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.SqlServer,
                SchemasToInclude = ["dbo"],
                TablesToIgnore =
                [
                    new Table("dbo", "__EFMigrationsHistory")
                ]
            });
    }

    public CommentsDbContext CreateDbContext()
    {
        var options =
            new DbContextOptionsBuilder<CommentsDbContext>()
                .UseSqlServer(
                    ConnectionString,
                    sqlOptions => sqlOptions.CommandTimeout(30))
                .Options;

        return new CommentsDbContext(options);
    }

    public async Task ResetDatabaseAsync()
    {
        var respawner = _respawner
            ?? throw new InvalidOperationException(
                "Database fixture has not been initialized.");

        await using var connection =
            new SqlConnection(ConnectionString);

        await connection.OpenAsync();

        await respawner.ResetAsync(connection);
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}
