using Comments.Application.Abstractions.Persistence;
using Comments.Application.Comments.Models;
using Comments.Application.Common.Exceptions;

namespace Comments.Application.Comments.Queries.GetCommentById;

public sealed class GetCommentByIdHandler(
    ICommentReadRepository repository)
{
    public async Task<CommentDto> HandleAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            throw new ValidationException(
                new Dictionary<string, string[]>
                {
                    ["id"] = ["Comment ID must be positive."]
                });
        }

        return await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(
                $"Comment {id} was not found.");
    }
}
