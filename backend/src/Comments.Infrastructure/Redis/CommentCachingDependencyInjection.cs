using Comments.Application.Abstractions.Caching;
using Comments.Application.Abstractions.Persistence;
using Comments.Infrastructure.Persistence.Repositories;
using Comments.Infrastructure.Redis.Caching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Comments.Infrastructure.Redis;

public static class CommentCachingDependencyInjection
{
    public static IServiceCollection AddCommentCaching(
        this IServiceCollection services)
    {
        services.AddSingleton<RedisCommentPageCache>();

        services.AddSingleton<ICommentListCacheInvalidator>(
            provider => provider.GetRequiredService<RedisCommentPageCache>());

        services.AddScoped<CommentReadRepository>();

        services.Replace(
            ServiceDescriptor.Scoped<
                ICommentReadRepository,
                CachedCommentReadRepository>());

        return services;
    }
}
