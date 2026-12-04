using System.Text.Json;

namespace ResQ.API.Middleware;

// The guard at the door for errors. Every request passes through here.
// 1) If the code crashes -> a tidy 500 JSON (no secrets like table names or file paths).
// 2) If the answer is an error with no text (401, 403, 404...) -> add a tidy JSON message.
// So every error always looks the same: { "status": 500, "message": "...", "traceId": "..." }
public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);

            // An error without a body (e.g. 401 from the JWT guard) -> give it a message.
            if (context.Response.StatusCode >= 400 && !context.Response.HasStarted && context.Response.ContentLength is null or 0
                && string.IsNullOrEmpty(context.Response.ContentType))
            {
                await WriteAsync(context, context.Response.StatusCode, DefaultMessage(context.Response.StatusCode));
            }
        }
        catch (Exception ex)
        {
            // The full details go to the server log only (for us), never to the user.
            _logger.LogError(ex, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path);

            if (context.Response.HasStarted) throw;
            context.Response.Clear();
            await WriteAsync(context, StatusCodes.Status500InternalServerError, "Something went wrong. Please try again later.");
        }
    }

    private static Task WriteAsync(HttpContext context, int status, string message)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        var body = JsonSerializer.Serialize(new { status, message, traceId = context.TraceIdentifier });
        return context.Response.WriteAsync(body);
    }

    private static string DefaultMessage(int status) => status switch
    {
        401 => "Please log in first.",
        403 => "You are not allowed to do this.",
        404 => "Not found.",
        405 => "This method is not allowed here.",
        413 => "The file is too big.",
        415 => "Wrong content type.",
        _ => "The request could not be completed."
    };
}
