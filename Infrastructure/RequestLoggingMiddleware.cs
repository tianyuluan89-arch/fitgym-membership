using System.Diagnostics;
using System.Security.Claims;

namespace FitGym.Infrastructure
{
    /// <summary>
    /// One structured log line per request: method, path, status, duration and the
    /// caller. Business logs say what happened, this one says which request caused it
    /// and how long it took, which is what a slow-endpoint report needs.
    /// </summary>
    public class RequestLoggingMiddleware
    {
        private const int SlowRequestMilliseconds = 500;

        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;

        public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                await _next(context);
            }
            finally
            {
                stopwatch.Stop();
                var elapsed = stopwatch.ElapsedMilliseconds;
                var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";
                var role = context.User.FindFirst(ClaimTypes.Role)?.Value ?? "none";

                _logger.LogInformation(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMilliseconds} ms (user {UserId}, role {Role}, trace {TraceId})",
                    context.Request.Method,
                    context.Request.Path.Value,
                    context.Response.StatusCode,
                    elapsed,
                    userId,
                    role,
                    context.TraceIdentifier);

                if (elapsed >= SlowRequestMilliseconds)
                {
                    _logger.LogWarning(
                        "Slow request: {Method} {Path} took {ElapsedMilliseconds} ms",
                        context.Request.Method,
                        context.Request.Path.Value,
                        elapsed);
                }
            }
        }
    }
}