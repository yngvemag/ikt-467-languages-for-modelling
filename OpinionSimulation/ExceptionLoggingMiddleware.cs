namespace OpinionSimulation;

/// <summary>
/// Catches any unhandled exception that escapes the rest of the pipeline,
/// logs it with full stack trace via the application logger, then re-throws
/// so ASP.NET Core's built-in error handling can still produce the error response.
/// </summary>
public sealed class ExceptionLoggingMiddleware(RequestDelegate next, ILogger<ExceptionLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Unhandled exception — {Method} {Path}{Query}",
                context.Request.Method,
                context.Request.Path,
                context.Request.QueryString);
            throw;
        }
    }
}
