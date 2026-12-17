using System.Linq.Expressions;
using Comments.Application.Comments.Models;
using Comments.Domain.Entities;

namespace Comments.Infrastructure.Persistence.Repositories;

internal static class CommentProjection
{
    public static readonly Expression<Func<Comment, CommentDto>> ToDto =
        comment => new CommentDto(
            comment.Id,
            comment.ParentCommentId,
            comment.UserName,
            comment.Email,
            comment.HomePage,
            comment.Text,
            comment.CreatedAt,
            comment.Replies.Any(),
            comment.Attachment == null
                ? null
                : new AttachmentDto(
                    comment.Attachment.Id,
                    comment.Attachment.FileName,
                    comment.Attachment.ContentType,
                    comment.Attachment.OriginalSize,
                    comment.Attachment.ProcessedSize,
                    comment.Attachment.Status.ToString()));
}
