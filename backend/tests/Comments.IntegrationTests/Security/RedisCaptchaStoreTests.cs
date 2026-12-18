using Comments.Application.Common.Exceptions;
using Comments.Infrastructure.Security.Captcha;
using Comments.IntegrationTests.Collections;
using Comments.IntegrationTests.Fixtures;

namespace Comments.IntegrationTests.Security;

[Collection(RedisCollection.Name)]
public sealed class RedisCaptchaStoreTests(
    RedisFixture fixture)
{
    private RedisCaptchaStore CreateStore()
    {
        return new RedisCaptchaStore(fixture.Connection);
    }

    [Fact]
    public async Task SaveAsync_StoresValueWithExpiration()
    {
        var store = CreateStore();
        var id = Guid.NewGuid();

        await store.SaveAsync(
            id,
            "TEST_HASH",
            TimeSpan.FromMinutes(5));

        var database = fixture.Connection.GetDatabase();

        var key = $"comments:captcha:{id:N}";

        var value = await database.StringGetAsync(key);
        var ttl = await database.KeyTimeToLiveAsync(key);

        Assert.Equal("TEST_HASH", value.ToString());
        Assert.NotNull(ttl);

        Assert.InRange(
            ttl.Value.TotalSeconds,
            280,
            300);
    }

    [Fact]
    public async Task ConsumeAsync_ReturnsStoredValue()
    {
        var store = CreateStore();
        var id = Guid.NewGuid();

        await store.SaveAsync(
            id,
            "TEST_HASH",
            TimeSpan.FromMinutes(5));

        Assert.Equal(
            "TEST_HASH",
            await store.ConsumeAsync(id));
    }

    [Fact]
    public async Task ConsumeAsync_RemovesValue()
    {
        var store = CreateStore();
        var id = Guid.NewGuid();

        await store.SaveAsync(
            id,
            "TEST_HASH",
            TimeSpan.FromMinutes(5));

        await store.ConsumeAsync(id);

        Assert.Null(await store.ConsumeAsync(id));

        var exists = await fixture.Connection
            .GetDatabase()
            .KeyExistsAsync($"comments:captcha:{id:N}");

        Assert.False(exists);
    }

    [Fact]
    public async Task ConsumeAsync_ReturnsNullForUnknownKey()
    {
        var store = CreateStore();

        Assert.Null(
            await store.ConsumeAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task SaveAsync_DoesNotOverwriteExistingChallenge()
    {
        var store = CreateStore();
        var id = Guid.NewGuid();

        await store.SaveAsync(
            id,
            "ORIGINAL_HASH",
            TimeSpan.FromMinutes(5));

        await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => store.SaveAsync(
                id,
                "REPLACEMENT_HASH",
                TimeSpan.FromMinutes(5)));

        Assert.Equal(
            "ORIGINAL_HASH",
            await store.ConsumeAsync(id));
    }

    [Fact]
    public async Task ConsumeAsync_RejectsExpiredChallenge()
    {
        var store = CreateStore();
        var id = Guid.NewGuid();

        await store.SaveAsync(
            id,
            "TEST_HASH",
            TimeSpan.FromMilliseconds(200));

        var database = fixture.Connection.GetDatabase();

        var key = $"comments:captcha:{id:N}";

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(5));

        while (await database.KeyExistsAsync(key))
        {
            await Task.Delay(
                50,
                timeout.Token);
        }

        Assert.Null(await store.ConsumeAsync(id));
    }

    [Fact]
    public async Task ConsumeAsync_IsAtomicUnderConcurrency()
    {
        var store = CreateStore();
        var id = Guid.NewGuid();

        await store.SaveAsync(
            id,
            "TEST_HASH",
            TimeSpan.FromMinutes(5));

        var tasks = Enumerable.Range(0, 32)
            .Select(_ => store.ConsumeAsync(id))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results, value => value == "TEST_HASH");

        Assert.Equal(
            31,
            results.Count(value => value is null));
    }

    [Fact]
    public async Task SaveAsync_ObservesCancellation()
    {
        var store = CreateStore();
        var id = Guid.NewGuid();

        using var cancellation = new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => store.SaveAsync(
                id,
                "TEST_HASH",
                TimeSpan.FromMinutes(5),
                cancellation.Token));

        Assert.Null(await store.ConsumeAsync(id));
    }
}
