using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BusinessTwin.Api.Data;
using Microsoft.EntityFrameworkCore;
using static BusinessTwin.Api.Tests.TestData;

namespace BusinessTwin.Api.Tests;

/// <summary>
/// The security controls around requests and sessions (docs/security.md). Each test proves one control works by
/// attempting what it should stop.
/// </summary>
public class HardeningTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private HttpClient Anonymous() => api.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

    [Theory]
    [InlineData("/api/health/live")]       // public
    [InlineData("/api/scenarios")]         // 401
    [InlineData("/api/does-not-exist")]    // 404
    public async Task Every_response_carries_the_security_headers(string path)
    {
        api.EnsureDatabase();
        var response = await Anonymous().GetAsync(path);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.True(response.Headers.CacheControl?.NoStore, "API responses must not be cached");
        Assert.True(response.Headers.Contains("Server-Timing"), "every response is timed");
    }

    [Fact]
    public async Task The_session_cookie_is_host_only_secure_http_only_and_same_site_strict()
    {
        var email = NewEmail();
        await api.SignedInClientAsync(email);
        var client = Anonymous();

        var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password = ApiFactory.Password });

        var cookie = login.Headers.GetValues("Set-Cookie").Single(c => c.Contains("bt_session")).ToLowerInvariant();
        Assert.StartsWith("__host-bt_session=", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/", cookie);
        Assert.DoesNotContain("domain=", cookie);
    }

    [Fact]
    public async Task A_signed_out_cookie_cannot_be_replayed()
    {
        var email = NewEmail();
        await api.SignedInClientAsync(email);
        var client = Anonymous();
        var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password = ApiFactory.Password });
        var cookie = login.Headers.GetValues("Set-Cookie").Single(c => c.Contains("bt_session")).Split(';')[0];

        var withCookie = () => new HttpRequestMessage(HttpMethod.Get, "/api/auth/manage/info") { Headers = { { "Cookie", cookie } } };
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(withCookie())).StatusCode);

        var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout") { Headers = { { "Cookie", cookie } } };
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(logout)).StatusCode);

        // The server deleted the session; a copy of the old cookie (stolen or cached) is worthless now.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(withCookie())).StatusCode);
    }

    [Fact]
    public async Task Sign_in_never_hands_out_bearer_tokens()
    {
        var email = NewEmail();
        await api.SignedInClientAsync(email);

        var response = await Anonymous().PostAsJsonAsync("/api/auth/login", new { email, password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("accessToken", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("POST", "/api/auth/refresh")]
    [InlineData("POST", "/api/auth/forgotPassword")]
    [InlineData("POST", "/api/auth/resetPassword")]
    [InlineData("POST", "/api/auth/manage/info")]
    [InlineData("POST", "/api/auth/manage/2fa")]
    [InlineData("GET", "/api/auth/confirmEmail?userId=x&code=y")]
    public async Task Unused_identity_endpoints_are_switched_off_even_when_signed_in(string method, string path)
    {
        var client = await api.SignedInClientAsync(NewEmail());
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST") request.Content = new StringContent("{\"email\":\"a@example.test\"}", Encoding.UTF8, "application/json");

        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(request)).StatusCode);
    }

    [Theory]
    [InlineData("cross-site")]
    [InlineData("same-site")]
    public async Task A_state_changing_request_from_another_site_is_refused_and_changes_nothing(string fetchSite)
    {
        var client = await OwnerWithBaselineAsync(api);
        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/business") { Headers = { { "Sec-Fetch-Site", fetchSite } } };

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/business")).StatusCode);
    }

    [Fact]
    public async Task Requests_from_the_app_itself_pass_the_cross_site_guard()
    {
        var client = await OwnerWithBaselineAsync(api);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/scenarios/simulate")
        {
            Headers = { { "Sec-Fetch-Site", "same-origin" } },
            Content = JsonContent.Create(new { horizonMonths = 12, changes = new[] { Hire() } }),
        };

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task An_oversized_request_is_refused_before_it_is_read()
    {
        var client = await OwnerWithBaselineAsync(api);
        var huge = new string('x', (int)RequestGuardsLimit + 1);

        var response = await client.PostAsync("/api/scenarios", new StringContent($"{{\"name\":\"{huge}\"}}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    private static long RequestGuardsLimit => BusinessTwin.Api.Infrastructure.RequestGuards.MaxRequestBytes;

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_password()
    {
        var email = NewEmail();
        await api.SignedInClientAsync(email);
        var client = Anonymous();
        Task<HttpResponseMessage> SignIn(string password) =>
            client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password });

        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn("Wrong-password-9")).StatusCode);

        var right = await SignIn(ApiFactory.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, right.StatusCode);
        Assert.Contains("LockedOut", await right.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Deleting_the_account_needs_the_password_and_then_removes_every_row_of_the_owner()
    {
        var email = NewEmail();
        var client = await OwnerWithBaselineAsync(api, email);
        await Json(await client.PostAsJsonAsync("/api/scenarios", Plan(changes: [Hire(), Marketing()])));
        var businessId = Guid.Parse((await Json(await client.GetAsync("/api/business"))).GetProperty("id").GetString()!);

        var wrong = await ApiFactory.DeleteAccountAsync(client, "Not-my-password-1");
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/business")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await ApiFactory.DeleteAccountAsync(client)).StatusCode);

        var (scope, db) = api.NewDbContext();
        using (scope)
        {
            var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleOrDefaultAsync();
            Assert.Null(userId);
            Assert.Equal(0, await db.Businesses.CountAsync(b => b.Id == businessId));
            Assert.Equal(0, await db.Baselines.CountAsync(b => b.BusinessId == businessId));
            Assert.Equal(0, await db.Scenarios.CountAsync(s => s.Baseline!.BusinessId == businessId));
            // Changes and estimates of the deleted plans must be gone too (no orphans left behind).
            Assert.Equal(0, await db.Changes.CountAsync(c => !db.Scenarios.Any(s => s.Id == c.ScenarioId)));
            Assert.Equal(0, await db.Estimates.CountAsync(e => !db.Changes.Any(c => c.Id == e.ChangeId)));
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/business")).StatusCode);
    }

    [Fact]
    public async Task Error_responses_do_not_leak_internals()
    {
        var client = await OwnerWithBaselineAsync(api);

        var response = await client.PostAsync("/api/scenarios", new StringContent("{ not json", Encoding.UTF8, "application/json"));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("   at ", body);           // stack trace lines
        Assert.DoesNotContain("BusinessTwin.Api", body);  // type and namespace names
        Assert.DoesNotContain("Exception", body);
    }
}

/// <summary>A factory with the real, strict rate limits.</summary>
public sealed class StrictLimitsFactory : ApiFactory
{
    protected override Dictionary<string, string?> Settings => new()
    {
        ["RateLimiting:AuthPerMinute"] = "3",
        ["RateLimiting:ApiPerMinute"] = "20",
    };
}

/// <summary>Rate limits stop floods and password guessing, per client, without affecting other clients.</summary>
public class RateLimitTests(StrictLimitsFactory api) : IClassFixture<StrictLimitsFactory>
{
    private HttpClient Client(string ip)
    {
        var client = api.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Forwarded-For", ip);
        return client;
    }

    [Fact]
    public async Task Sign_in_attempts_are_limited_per_client_and_say_when_to_retry()
    {
        api.EnsureDatabase();
        var attacker = Client("203.0.113.7");
        var body = new { email = "victim@example.test", password = "Guess-123456" };

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++) statuses.Add((await attacker.PostAsJsonAsync("/api/auth/login?useCookies=true", body)).StatusCode);
        var blocked = await attacker.PostAsJsonAsync("/api/auth/login?useCookies=true", body);

        Assert.Equal(HttpStatusCode.Unauthorized, statuses[0]);
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[3]);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.RetryAfter is not null, "429 must say when to retry");
        Assert.Equal("Too many requests", (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());

        // Someone else is not affected by the attacker's limit.
        var other = await Client("198.51.100.20").PostAsJsonAsync("/api/auth/login?useCookies=true", body);
        Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);
    }

    [Fact]
    public async Task A_flood_of_api_calls_is_limited_but_health_checks_never_are()
    {
        api.EnsureDatabase();
        var flooder = Client("192.0.2.55");

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 25; i++) statuses.Add((await flooder.GetAsync("/api/scenarios")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, statuses[0]);
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
        Assert.Equal(HttpStatusCode.OK, (await flooder.GetAsync("/api/health/live")).StatusCode);
    }
}
