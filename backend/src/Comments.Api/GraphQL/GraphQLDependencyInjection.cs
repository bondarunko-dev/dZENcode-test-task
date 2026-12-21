using Comments.Api.Security;

namespace Comments.Api.GraphQL;

public static class GraphQLDependencyInjection
{
    public static void AddCommentsGraphQL(
        this WebApplicationBuilder builder)
    {
        builder.AddGraphQL()
            .AddQueryType<CommentsQuery>()
            .AddErrorFilter(error => GraphQLErrorFilter.OnError(error))
            .AddMaxExecutionDepthRule(10)
            .ModifyRequestOptions(options =>
            {
                options.ExecutionTimeout = TimeSpan.FromSeconds(15);
                options.IncludeExceptionDetails = false;
            })
            .ModifyCostOptions(options =>
            {
                options.MaxFieldCost = 100;
                options.MaxTypeCost = 2000;
                options.DefaultListSize = 25;
                options.EnforceCostLimits = true;
            });
    }

    public static void MapCommentsGraphQL(
        this WebApplication app)
    {
        app.MapGraphQLHttp("/graphql")
            .WithOptions(options =>
            {
                options.EnableGetRequests = false;
                options.EnableMultipartRequests = false;
            })
            .RequireRateLimiting(RateLimitingPolicies.CommentRead);
    }
}
