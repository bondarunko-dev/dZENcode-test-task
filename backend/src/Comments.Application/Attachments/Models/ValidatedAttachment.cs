namespace Comments.Application.Attachments.Models;

public sealed record ValidatedAttachment(
    string FileName,
    string ContentType,
    string Extension,
    long Length,
    int? Width,
    int? Height);
