using System.Net;
using System.Text;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BusinessTwin.Api.Tests;

/// <summary>
/// Every endpoint the app maps is tried without signing in. Only the short public list may answer; everything else must
/// say 401. Because the list of endpoints is read from the running app, a new endpoint that forgets [Authorize] or
/// RequireAuthorization() fails this test straight away.
/// </summary>
public class AuthRequiredTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    /// <summary>The only endpoints that work without signing in.</summary>
    private static readonly HashSet<string> Public =
    [
        "POST /api/auth/register",
        "POST /api/auth/login",
        "GET /api/health",
        "GET /api/health/live",
    ];

    /// <summary>Identity endpoints the app switches off (see RequestGuards). They must not answer at all.</summary>
    private static readonly HashSet<string> Disabled =
    [
        "POST /api/auth/refresh",
        "GET /api/auth/confirmEmail",
        "POST /api/auth/resendConfirmationEmail",
        "POST /api/auth/forgotPassword",
        "POST /api/auth/resetPassword",
        "POST /api/auth/manage/2fa",
        "POST /api/auth/manage/info",
    ];

    private IEnumerable<(string Method, string Template)> Endpoints()
    {
        api.EnsureDatabase();
        var sources = api.Services.GetRequiredService<IEnumerable<EndpointDataSource>>();
        return sources.SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []).Select(m => (m, "/" + e.RoutePattern.RawText!.TrimStart('/'))))
            .Distinct();
    }

    private static string Url(string template) =>
        System.Text.RegularExpressions.Regex.Replace(template, @"\{[^}]+\}", Guid.NewGuid().ToString());

    [Fact]
    public async Task Every_non_public_endpoint_refuses_anonymous_requests()
    {
        var anonymous = api.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var failures = new List<string>();
        var checkedCount = 0;

        foreach (var (method, template) in Endpoints())
        {
            var key = $"{method} {template}";
            if (Public.Contains(key)) continue;

            var request = new HttpRequestMessage(new HttpMethod(method), Url(template));
            if (method is "POST" or "PUT" or "DELETE")
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            var status = (await anonymous.SendAsync(request)).StatusCode;

            var expected = Disabled.Contains(key) ? HttpStatusCode.NotFound : HttpStatusCode.Unauthorized;
            if (status != expected) failures.Add($"{key} answered {(int)status}, expected {(int)expected}");
            checkedCount++;
        }

        Assert.True(checkedCount >= 20, $"Only {checkedCount} endpoints found: endpoint discovery is broken.");
        Assert.Empty(failures);
    }

    [Fact]
    public void The_public_endpoints_are_exactly_the_expected_ones()
    {
        // Fails if a public endpoint is renamed or removed (the list above would then silently protect nothing).
        var mapped = Endpoints().Select(e => $"{e.Method} {e.Template}").ToHashSet();
        Assert.Subset(mapped, Public);
    }
}
