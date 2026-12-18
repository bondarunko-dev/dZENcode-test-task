using Comments.Api.Security;
using Comments.Application.Attachments.Queries.GetAttachmentContent;
using Comments.Application.Common.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Comments.Api.Controllers;

[ApiController]
[Route("api/attachments")]
public sealed class AttachmentsController(
    GetAttachmentContentHandler handler) : ControllerBase
{
    [HttpGet("{id:long}/content")]
    [EnableRateLimiting(RateLimitingPolicies.CommentRead)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetContent(
        long id,
        CancellationToken cancellationToken)
    {
        try
        {
            var file = await handler.HandleAsync(
                id,
                cancellationToken);

            Response.RegisterForDispose(file);

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Content-Disposition"] = "inline";
            Response.Headers["Cache-Control"] = "no-store";

            var contentType = file.ContentType == "text/plain"
                ? "text/plain; charset=utf-8"
                : file.ContentType;

            return File(
                file.Content,
                contentType,
                enableRangeProcessing: false);
        }
        catch (AttachmentNotReadyException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Attachment is unavailable",
                detail: exception.Message);
        }
    }
}
