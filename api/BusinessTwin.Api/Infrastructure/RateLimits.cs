using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BusinessTwin.Api.Infrastructure;

/// <summary>Limits from configuration section <c>RateLimiting</c>; the defaults suit a small owner-facing app.</summary>
public sealed class RateLimitOptions
{
    /// <summary>Sign-in, registration, password change and account deletion per client per minute.</summary>
    public int AuthPerMinute { get; set; } = 10;

    /// <summary>All other API requests per signed-in owner (or anonymous client) per minute. The live preview
    /// sends at most about two requests per second while the owner types.</summary>
    public int ApiPerMinute { get; set; } = 300;
}

/// <summary>
/// Request rate limits (ASP.NET Core rate limiting middleware). Two layers:
/// a global limit per owner (or per client IP when signed out) on every API call, and a strict "auth" policy on the
/// endpoints a password guesser would hammer. Identity's account lockout stays the main brute-force defence: it
/// works per account, whatever the IP. A rejected request gets 429 with Retry-After.
/// </summary>
public static class RateLimits
{
    public const string AuthPolicy = "auth";

    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var options = config.GetSection("RateLimiting").Get<RateLimitOptions>() ?? new RateLimitOptions();

        return services.AddRateLimiter(limiter =>
        {
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                IsHealthCheck(http)
                    ? RateLimitPartition.GetNoLimiter("health")
                    : RateLimitPartition.GetSlidingWindowLimiter(PartitionKey(http), _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = options.ApiPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 6,
                        QueueLimit = 0,
                    }));

            limiter.AddPolicy(AuthPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                $"auth:{ClientIp(http)}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.AuthPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));

            limiter.OnRejected = async (context, ct) =>
            {
                var response = context.HttpContext.Response;
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : TimeSpan.FromMinutes(1);
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                await response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many requests",
                    Detail = "Please wait a moment and try again.",
                }, options: (System.Text.Json.JsonSerializerOptions?)null, contentType: "application/problem+json", cancellationToken: ct);
            };
        });
    }

    private static bool IsHealthCheck(HttpContext http) => http.Request.Path.StartsWithSegments("/api/health");

    private static string PartitionKey(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId ? $"user:{userId}" : $"ip:{ClientIp(http)}";

    /// <summary>
    /// The client's IP for rate limiting only (never stored). In production the request passes Vercel, which
    /// overwrites <c>X-Forwarded-For</c> with the visitor's IP, then Render, which appends Vercel's. The first entry is
    /// therefore the visitor. A caller that bypasses Vercel can forge it, which only changes their own rate-limit bucket;
    /// the per-account lockout still applies. Without the header (local runs, tests) the connection's IP is used.
    /// </summary>
    public static string ClientIp(HttpContext http)
    {
        var forwarded = http.Request.Headers["X-Forwarded-For"].ToString();
        var first = forwarded.Split(',', 2)[0].Trim();
        if (IPAddress.TryParse(first, out var ip)) return ip.ToString();
        return http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
