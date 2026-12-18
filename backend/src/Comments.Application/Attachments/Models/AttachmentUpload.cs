namespace Comments.Application.Attachments.Models;

public sealed record AttachmentUpload(
    string FileName,
    string ContentType,
    long Length,
    Stream Content);
