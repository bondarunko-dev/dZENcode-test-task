namespace Comments.Application.Common.Exceptions;

public sealed class ServiceUnavailableException(
    string message,
    Exception? innerException = null)
    : Exception(message, innerException);
