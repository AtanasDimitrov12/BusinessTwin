using Microsoft.AspNetCore.Mvc;

namespace BusinessTwin.Api.Infrastructure;

/// <summary>
/// Small request-level defences that run before routing:
/// security headers on every response, a request size cap, a cross-site request guard, and switching off the
/// Identity endpoints this app does not use. Each one is covered by tests in <c>HardeningTests</c>.
/// </summary>
public static class RequestGuards
{
    /// <summary>JSON requests of this app are a few kB; a plan with ten changes is well under 10 kB.</summary>
    public const long MaxRequestBytes = 64 * 1024;

    /// <summary>
    /// Identity endpoints that are mapped by <c>MapIdentityApi</c> but not part of this app. Without an email sender,
    /// confirmation and reset codes cannot reach the owner, and bearer tokens (refresh) would bypass the server-side
    /// sessions that let the owner sign devices out. The built-in password/email change (POST manage/info) would bypass
    /// <c>/api/auth/password</c>, which counts wrong attempts towards the lockout. Answer 404 as if they did not exist.
    /// </summary>
    private static readonly (string Method, string Path)[] Disabled =
    [
        ("POST", "/api/auth/refresh"),
        ("GET", "/api/auth/confirmEmail"),
        ("POST", "/api/auth/resendConfirmationEmail"),
        ("POST", "/api/auth/forgotPassword"),
        ("POST", "/api/auth/resetPassword"),
        ("POST", "/api/auth/manage/2fa"),
        ("POST", "/api/auth/manage/info"),
    ];

    public static bool IsDisabled(string method, PathString path) =>
        Disabled.Any(d => HttpMethods.Equals(d.Method, method) && path.Equals(d.Path, StringComparison.OrdinalIgnoreCase));

    /// <summary>Hides the disabled Identity endpoints from the OpenAPI document too.</summary>
    public static TBuilder HideDisabledIdentityEndpoints<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpoint =>
        {
            if (endpoint is not RouteEndpointBuilder route) return;
            var methods = endpoint.Metadata.OfType<HttpMethodMetadata>().SelectMany(m => m.HttpMethods);
            var pattern = route.RoutePattern.RawText ?? "";
            if (methods.Any(m => Disabled.Any(d => HttpMethods.Equals(d.Method, m)
                    && d.Path.EndsWith(pattern.StartsWith('/') ? pattern : "/" + pattern, StringComparison.OrdinalIgnoreCase))))
                endpoint.Metadata.Add(new ExcludeFromDescriptionAttribute());
        });
        return builder;
    }

    public static IApplicationBuilder UseRequestGuards(this IApplicationBuilder app) => app.Use(async (http, next) =>
    {
        var request = http.Request;
        var response = http.Response;

        // Security headers. The API only returns JSON, so nothing may be framed, sniffed, cached or run as a document.
        var headers = response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        if (request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";

        if (request.ContentLength > MaxRequestBytes)
        {
            await Reject(http, StatusCodes.Status413PayloadTooLarge, "Request too large", "This request is larger than the app accepts.");
            return;
        }

        // Cross-site request guard (defence in depth next to the SameSite=Strict cookie). Browsers send Sec-Fetch-Site
        // on every request; a state-changing request started by another site is refused. Requests without the header
        // (old browsers, non-browser clients) pass, and the SameSite cookie still protects them.
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !HttpMethods.IsOptions(request.Method)
            && request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
        {
            await Reject(http, StatusCodes.Status403Forbidden, "Cross-site request refused", "This request did not come from Business Twin.");
            return;
        }

        if (IsDisabled(request.Method, request.Path))
        {
            await Reject(http, StatusCodes.Status404NotFound, "Not found", null);
            return;
        }

        // Sign-in issues a session cookie only. Bearer tokens would not be listed under the owner's signed-in devices
        // and could not be signed out from there.
        if (HttpMethods.IsPost(request.Method) && request.Path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase)
            && !IsTrue(request.Query["useCookies"]) && !IsTrue(request.Query["useSessionCookies"]))
        {
            await Reject(http, StatusCodes.Status400BadRequest, "Cookie sign-in only", "Sign in with useCookies=true.");
            return;
        }

        await next(http);
    });

    private static bool IsTrue(string? value) => bool.TryParse(value, out var b) && b;

    private static Task Reject(HttpContext http, int status, string title, string? detail)
    {
        http.Response.StatusCode = status;
        return http.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = status, Title = title, Detail = detail },
            options: (System.Text.Json.JsonSerializerOptions?)null,
            contentType: "application/problem+json");
    }
}
