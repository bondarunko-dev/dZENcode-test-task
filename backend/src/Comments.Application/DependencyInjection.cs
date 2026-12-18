using Comments.Application.Attachments.Queries.GetAttachmentContent;
using Comments.Application.Attachments.Processing;
using Comments.Application.Comments.Commands.CreateComment;
using Comments.Application.Comments.Queries.GetCommentById;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Comments.Queries.GetReplies;
using Comments.Application.IntegrationEvents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Comments.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services)
    {
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);

        services.AddSingleton<DomainEventMapper>();
        services.AddSingleton<CreateCommentValidator>();

        services.AddScoped<CreateCommentHandler>();
        services.AddScoped<CreateCommentWithAttachmentHandler>();
        services.AddScoped<AttachmentClaimHandler>();
        services.AddScoped<GetAttachmentContentHandler>();
        services.AddScoped<GetCommentByIdHandler>();
        services.AddScoped<GetCommentsHandler>();
        services.AddScoped<GetRepliesHandler>();

        return services;
    }
}
