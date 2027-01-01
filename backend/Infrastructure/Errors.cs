using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;

namespace SnookerClubApi.Infrastructure;

/// <summary>A problem the user can understand and act on. The message is shown on screen.</summary>
public class AppException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;

    public static AppException Invalid(string message) => new(400, message);
    public static AppException Forbidden(string message) => new(403, message);
    public static AppException NotFound(string message) => new(404, message);
    public static AppException Conflict(string message) => new(409, message);
}

public class ErrorHandler(ILogger<ErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellation)
    {
        var (status, message) = exception switch
        {
            AppException e => (e.Status, e.Message),
            BadHttpRequestException e => (e.StatusCode, "The request was not valid."),
            // Unique index: someone else did the same thing first.
            SqlException { Number: 2601 or 2627 } => (409, "This was already done or already exists. Refresh and check."),
            SqlException { Number: 1205 } => (409, "The system was busy. Please try again."),
            _ => (500, "Something went wrong. Please try again."),
        };
        if (status >= 500) logger.LogError(exception, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { message }, cancellation);
        return true;
    }
}
