namespace Comments.Application.Common.Exceptions;

public sealed class AttachmentNotReadyException : Exception
{
    public AttachmentNotReadyException(string message)
        : base(message)
    {
    }
}
