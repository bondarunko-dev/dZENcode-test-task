using Comments.IntegrationTests.Fixtures;

namespace Comments.IntegrationTests.Collections;

[CollectionDefinition(Name)]
public sealed class SqlServerCollection
    : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server Integration Tests";
}
