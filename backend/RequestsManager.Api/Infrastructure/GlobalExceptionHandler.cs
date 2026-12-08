using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace RequestsManager.Api.Infrastructure;

/// <summary>
/// טיפול גלובלי בחריגות שלא טופלו: לוג אחד עם ההקשר, ותשובת ProblemDetails אחידה
/// בלי Stack Trace או פרטים פנימיים.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    /// <summary>Client Closed Request (המוסכמה של nginx). אין קוד תקני לבקשה שהלקוח ביטל.</summary>
    private const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            // הלקוח ביטל את הבקשה (למשל switchMap ב-Angular כשהחיפוש משתנה). זה לא באג, ולכן אין לוג שגיאה.
            logger.LogInformation("Request {Method} {Path} was cancelled by the client",
                httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        // נרשמים רק Method ו-Path, בלי Query String או Body שעשויים להכיל מידע רגיש.
        logger.LogError(exception, "Unhandled exception for {Method} {Path}",
            httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
                Detail = "Please try again later. Use the traceId when reporting the problem."
            }
        });
    }
}
