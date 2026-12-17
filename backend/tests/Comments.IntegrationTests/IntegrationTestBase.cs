using Comments.Infrastructure.Persistence;
using Comments.IntegrationTests.Collections;
using Comments.IntegrationTests.Fixtures;

namespace Comments.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public abstract class IntegrationTestBase(
    SqlServerFixture fixture) : IAsyncLifetime
{
    protected SqlServerFixture Fixture { get; } = fixture;

    protected CommentsDbContext CreateDbContext()
    {
        return Fixture.CreateDbContext();
    }

    public Task InitializeAsync()
    {
        return Fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }
}
