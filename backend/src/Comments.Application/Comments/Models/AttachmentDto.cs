namespace Comments.Application.Comments.Models;

public sealed record AttachmentDto(
    long Id,
    string FileName,
    string ContentType,
    long OriginalSize,
    long? ProcessedSize,
    string Status);
