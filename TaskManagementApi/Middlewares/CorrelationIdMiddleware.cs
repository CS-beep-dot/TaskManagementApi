using Microsoft.Extensions.Primitives;

namespace TaskManagementApi.Middlewares
{
    public class CorrelationIdMiddleware
    {
        private const string CorrelationIdHeaderName = "X-Correlation-Id";
        private readonly RequestDelegate _next;

        public CorrelationIdMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task Invoke(HttpContext context, ILogger<CorrelationIdMiddleware> logger)
        {
            string correlationId = GetCorrelationId(context);

            context.Response.Headers[CorrelationIdHeaderName] = correlationId;

            using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
            {
                await _next(context);
            }
        }

        private static string GetCorrelationId(HttpContext context)
        {
            string? fromHeader = context.Request.Headers[CorrelationIdHeaderName].FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(fromHeader) && fromHeader.Length <= 64)
                return fromHeader;

            return Guid.NewGuid().ToString();
        }
    }
}