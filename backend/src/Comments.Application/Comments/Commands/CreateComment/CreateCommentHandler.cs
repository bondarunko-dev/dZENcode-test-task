using Comments.Application.Abstractions.Messaging;
using Comments.Application.Abstractions.Persistence;
using Comments.Application.Comments.Models;
using Comments.Application.Common.Exceptions;
using Comments.Application.IntegrationEvents;
using Comments.Domain.Entities;

namespace Comments.Application.Comments.Commands.CreateComment;

public sealed class CreateCommentHandler(
    ICommentRepository repository,
    IUnitOfWork unitOfWork,
    IOutboxWriter outboxWriter,
    DomainEventMapper eventMapper,
    CreateCommentValidator validator,
    TimeProvider timeProvider)
{
    public async Task<CommentDto> HandleAsync(
        CreateCommentCommand command,
        CancellationToken cancellationToken = default)
    {
        validator.Validate(command);

        await using var transaction =
            await unitOfWork.BeginTransactionAsync(cancellationToken);

        if (command.ParentCommentId is long parentId &&
            !await repository.ExistsAsync(parentId, cancellationToken))
        {
            throw new NotFoundException(
                $"Parent comment {parentId} was not found.");
        }

        var comment = Comment.Create(
            command.UserName,
            command.Email,
            command.HomePage,
            command.Text,
            timeProvider.GetUtcNow().UtcDateTime,
            command.ParentCommentId);

        repository.Add(comment);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        comment.RegisterCreated();

        foreach (var domainEvent in comment.DomainEvents)
        {
            outboxWriter.Add(eventMapper.Map(domainEvent));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        comment.ClearDomainEvents();

        return new CommentDto(
            comment.Id,
            comment.ParentCommentId,
            comment.UserName,
            comment.Email,
            comment.HomePage,
            comment.Text,
            comment.CreatedAt,
            false,
            null);
    }
}
