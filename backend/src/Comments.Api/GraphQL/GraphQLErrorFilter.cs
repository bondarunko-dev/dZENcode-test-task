using Comments.Application.Common.Exceptions;
using HotChocolate;

namespace Comments.Api.GraphQL;

public static class GraphQLErrorFilter
{
    public static IError OnError(IError error)
    {
        return error.Exception switch
        {
            ValidationException validation =>
                ErrorBuilder.FromError(error)
                    .SetMessage("Validation failed.")
                    .SetCode("VALIDATION_ERROR")
                    .SetExtension("validationErrors", validation.Errors)
                    .Build(),

            NotFoundException notFound =>
                error
                    .WithMessage(notFound.Message)
                    .WithCode("NOT_FOUND"),

            ServiceUnavailableException =>
                error
                    .WithMessage("Service temporarily unavailable.")
                    .WithCode("SERVICE_UNAVAILABLE"),

            OperationCanceledException => error,

            Exception =>
                error
                    .WithMessage("An unexpected error occurred.")
                    .WithCode("INTERNAL_ERROR"),

            _ => error
        };
    }
}
