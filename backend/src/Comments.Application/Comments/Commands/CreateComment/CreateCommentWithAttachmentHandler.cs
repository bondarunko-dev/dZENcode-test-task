using Comments.Application.Abstractions.Messaging;
using Comments.Application.Abstractions.Persistence;
using Comments.Application.Abstractions.Storage;
using Comments.Application.Attachments.Models;
using Comments.Application.Comments.Models;
using Comments.Application.Common.Exceptions;
using Comments.Application.IntegrationEvents;
using Comments.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Comments.Application.Comments.Commands.CreateComment;

public sealed class CreateCommentWithAttachmentHandler(
    ICommentRepository commentRepository,
    IAttachmentRepository attachmentRepository,
    IUnitOfWork unitOfWork,
    IOutboxWriter outboxWriter,
    IFileStorage fileStorage,
    DomainEventMapper eventMapper,
    CreateCommentValidator validator,
    TimeProvider timeProvider,
    ILogger<CreateCommentWithAttachmentHandler> logger)
{
    public async Task<CommentDto> HandleAsync(
        CreateCommentCommand command,
        AttachmentUpload upload,
        ValidatedAttachment validated,
        CancellationToken cancellationToken = default)
    {
        validator.Validate(command);

        if (command.ParentCommentId is long parentId &&
            !await commentRepository.ExistsAsync(
                parentId,
                cancellationToken))
        {
            throw new NotFoundException(
                $"Parent comment {parentId} was not found.");
        }

        var objectKey =
            $"originals/{Guid.NewGuid():N}{validated.Extension}";

        var commitStarted = false;

        try
        {
            upload.Content.Position = 0;

            await fileStorage.UploadAsync(
                objectKey,
                upload.Content,
                validated.ContentType,
                cancellationToken);

            await using var transaction =
                await unitOfWork.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var comment = Comment.Create(
                    command.UserName,
                    command.Email,
                    command.HomePage,
                    command.Text,
                    utcNow,
                    command.ParentCommentId);

                commentRepository.Add(comment);

                await unitOfWork.SaveChangesAsync(
                    cancellationToken);

                var attachment = Attachment.Create(
                    comment,
                    validated.FileName,
                    validated.ContentType,
                    objectKey,
                    validated.Length,
                    utcNow);

                attachmentRepository.Add(attachment);

                await unitOfWork.SaveChangesAsync(
                    cancellationToken);

                comment.RegisterCreated();
                attachment.RegisterUploaded();

                foreach (var domainEvent in comment.DomainEvents)
                {
                    outboxWriter.Add(
                        eventMapper.Map(domainEvent));
                }

                foreach (var domainEvent in attachment.DomainEvents)
                {
                    outboxWriter.Add(
                        eventMapper.Map(domainEvent));
                }

                await unitOfWork.SaveChangesAsync(
                    cancellationToken);

                commitStarted = true;

                await transaction.CommitAsync(
                    cancellationToken);

                comment.ClearDomainEvents();
                attachment.ClearDomainEvents();

                return new CommentDto(
                    comment.Id,
                    comment.ParentCommentId,
                    comment.UserName,
                    comment.Email,
                    comment.HomePage,
                    comment.Text,
                    comment.CreatedAt,
                    false,
                    new AttachmentDto(
                        attachment.Id,
                        attachment.FileName,
                        attachment.ContentType,
                        attachment.OriginalSize,
                        attachment.ProcessedSize,
                        attachment.Status.ToString()));
            }
            catch
            {
                if (!commitStarted)
                {
                    using var rollbackTimeout =
                        new CancellationTokenSource(
                            TimeSpan.FromSeconds(10));

                    try
                    {
                        await transaction.RollbackAsync(
                            rollbackTimeout.Token);
                    }
                    catch (Exception rollbackException)
                    {
                        logger.LogError(
                            rollbackException,
                            "Failed to roll back attachment transaction.");
                    }
                }

                throw;
            }
        }
        catch
        {
            if (!commitStarted)
            {
                await TryDeleteOriginalAsync(objectKey);
            }
            else
            {
                logger.LogWarning(
                    "Attachment transaction failed after commit started. " +
                    "Object {ObjectKey} retained for reconciliation.",
                    objectKey);
            }

            throw;
        }
    }

    private async Task TryDeleteOriginalAsync(string objectKey)
    {
        using var cleanupTimeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(15));

        try
        {
            await fileStorage.DeleteAsync(
                objectKey,
                cleanupTimeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Failed to remove orphaned object {ObjectKey}.",
                objectKey);
        }
    }
}
