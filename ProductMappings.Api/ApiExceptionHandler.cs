using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ProductMappings.Application;

namespace ProductMappings.Api;

public sealed record ApiErrorResponse(string ErrorCode, string Message);

public sealed class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is ApiException apiException)
        {
            await WriteErrorAsync(httpContext, apiException.StatusCode, apiException.ErrorCode, apiException.Message, cancellationToken);
            return true;
        }

        if (exception is BadHttpRequestException)
        {
            await WriteErrorAsync(httpContext, StatusCodes.Status400BadRequest, "VALIDATION_ERROR", "The request body or parameters are invalid.", cancellationToken);
            return true;
        }

        await WriteErrorAsync(httpContext, StatusCodes.Status500InternalServerError, "INTERNAL_ERROR", "An unexpected error occurred.", cancellationToken);
        return true;
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string errorCode, string message, CancellationToken cancellationToken)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new ApiErrorResponse(errorCode, message), cancellationToken);
    }
}
