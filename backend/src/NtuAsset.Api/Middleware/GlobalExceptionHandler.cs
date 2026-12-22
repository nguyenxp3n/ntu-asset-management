using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Domain.Common;

namespace NtuAsset.Api.Middleware;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is DomainException de)
        {
            var problem = new ProblemDetails
            {
                Status = de.StatusCode,
                Title = de.ErrorCode,
                Detail = de.Message,
                Instance = httpContext.Request.Path
            };
            problem.Extensions["errorCode"] = de.ErrorCode;

            httpContext.Response.StatusCode = de.StatusCode;
            await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            return true;
        }

        logger.LogError(exception, "Unhandled exception at {Path}", httpContext.Request.Path);
        var serverProblem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "INTERNAL_SERVER_ERROR",
            Detail = "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.",
            Instance = httpContext.Request.Path
        };
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(serverProblem, cancellationToken);
        return true;
    }
}
