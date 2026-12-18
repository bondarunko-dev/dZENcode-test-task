using Comments.IntegrationTests.Fixtures;

namespace Comments.IntegrationTests.Collections;

[CollectionDefinition(Name)]
public sealed class RedisCollection
    : ICollectionFixture<RedisFixture>
{
    public const string Name = "Redis";
}
