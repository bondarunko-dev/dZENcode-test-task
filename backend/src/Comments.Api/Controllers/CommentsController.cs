using Comments.Api.Security;
using Comments.Application.Attachments.Models;
using Microsoft.AspNetCore.RateLimiting;
using Comments.Api.Contracts.Comments;
using Comments.Application.Comments.Commands.CreateComment;
using Comments.Application.Comments.Commands.SubmitComment;
using Comments.Application.Comments.Models;
using Comments.Application.Comments.Queries.GetCommentById;
using Comments.Application.Comments.Queries.GetComments;
using Comments.Application.Comments.Queries.GetReplies;
using Comments.Application.Common.Exceptions;
using Comments.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;

namespace Comments.Api.Controllers;

[ApiController]
[Route("api/comments")]
public sealed class CommentsController(
    SubmitCommentHandler submitCommentHandler,
    GetCommentByIdHandler getCommentByIdHandler,
    GetCommentsHandler getCommentsHandler,
    GetRepliesHandler getRepliesHandler) : ControllerBase
{
    [HttpPost]
    [Consumes("application/json")]
    [EnableRateLimiting(RateLimitingPolicies.CommentWrite)]
    [ProducesResponseType<CommentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CommentDto>> Create(
        [FromBody] CreateCommentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateCommentCommand(
            request.UserName,
            request.Email,
            request.HomePage,
            request.Text,
            request.ParentCommentId);

        var submitCommand = new SubmitCommentCommand(
            command,
            request.CaptchaId,
            request.CaptchaAnswer);

        var result = await submitCommentHandler.HandleAsync(
            submitCommand,
            cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Id },
            result);
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = 12 * 1024 * 1024,
        ValueLengthLimit = 64 * 1024,
        ValueCountLimit = 16)]
    [EnableRateLimiting(RateLimitingPolicies.CommentWrite)]
    [ProducesResponseType<CommentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CommentDto>> CreateMultipart(
        [FromForm] CreateCommentFormRequest request,
        CancellationToken cancellationToken)
    {
        if (Request.Form.Files.Count > 1 ||
            (Request.Form.Files.Count == 1 &&
             request.Attachment is null))
        {
            throw new ValidationException(
                new Dictionary<string, string[]>
                {
                    ["attachment"] =
                    [
                        "Only one attachment is allowed."
                    ]
                });
        }

        var command = new CreateCommentCommand(
            request.UserName,
            request.Email,
            request.HomePage,
            request.Text,
            request.ParentCommentId);

        using var stream =
            request.Attachment?.OpenReadStream();

        AttachmentUpload? upload = null;

        if (request.Attachment is { } file &&
            stream is not null)
        {
            upload = new AttachmentUpload(
                file.FileName,
                file.ContentType,
                file.Length,
                stream);
        }

        var submitCommand = new SubmitCommentCommand(
            command,
            request.CaptchaId,
            request.CaptchaAnswer,
            upload);

        var result = await submitCommentHandler.HandleAsync(
            submitCommand,
            cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Id },
            result);
    }

    [HttpGet("{id:long}")]
    [EnableRateLimiting(RateLimitingPolicies.CommentRead)]
    [ProducesResponseType<CommentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentDto>> GetById(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await getCommentByIdHandler.HandleAsync(
            id,
            cancellationToken);

        return Ok(result);
    }

    [HttpGet]
    [EnableRateLimiting(RateLimitingPolicies.CommentRead)]
    [ProducesResponseType<PagedResult<CommentDto>>(
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<CommentDto>>> GetComments(
        [FromQuery] int page = 1,
        [FromQuery] CommentSortField sortBy = CommentSortField.CreatedAt,
        [FromQuery] SortDirection sortDirection = SortDirection.Desc,
        CancellationToken cancellationToken = default)
    {
        var query = new GetCommentsQuery(
            page,
            sortBy,
            sortDirection);

        var result = await getCommentsHandler.HandleAsync(
            query,
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:long}/replies")]
    [EnableRateLimiting(RateLimitingPolicies.CommentRead)]
    [ProducesResponseType<CursorPagedResult<CommentDto, ReplyCursor>>(
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CursorPagedResult<CommentDto, ReplyCursor>>>
        GetReplies(
            long id,
            [FromQuery] DateTimeOffset? cursorCreatedAt = null,
            [FromQuery] long? cursorId = null,
            CancellationToken cancellationToken = default)
    {
        if (cursorCreatedAt.HasValue != cursorId.HasValue)
        {
            throw new ValidationException(
                new Dictionary<string, string[]>
                {
                    ["cursor"] =
                    [
                        "Both cursorCreatedAt and cursorId must be provided."
                    ]
                });
        }

        ReplyCursor? cursor = null;

        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            cursor = new ReplyCursor(
                cursorCreatedAt.Value.UtcDateTime,
                cursorId.Value);
        }

        var query = new GetRepliesQuery(id, cursor);

        var result = await getRepliesHandler.HandleAsync(
            query,
            cancellationToken);

        return Ok(result);
    }
}
