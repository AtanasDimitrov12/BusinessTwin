using System.Text.Json;
using System.Text.Json.Serialization;
using BusinessTwin.Api.Data;
using BusinessTwin.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Kestrel: no Server header, and a small body limit (the same limit is enforced in RequestGuards for any host).
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MaxRequestBodySize = RequestGuards.MaxRequestBytes;
});

// Measuring: request timing, slow-query warnings, metrics; OTLP export when OTEL_EXPORTER_OTLP_ENDPOINT is set.
builder.Services.AddAppObservability(builder.Configuration, builder.Logging);

// Database: connection string comes from configuration (ConnectionStrings__Default, or Neon's DATABASE_URL_UNPOOLED /
// DATABASE_URL), never the repo. See DatabaseConnection.
var connectionString = DatabaseConnection.Resolve(builder.Configuration);
builder.Services.AddDbContext<AppDbContext>((services, options) => options
    .UseNpgsql(connectionString, npgsql => npgsql
        // A serverless database can drop a connection while it scales or wakes up: retry transient failures.
        .EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(3), errorCodesToAdd: null)
        .CommandTimeout(15))
    .UseSnakeCaseNamingConvention()
    .AddInterceptors(services.GetRequiredService<SlowQueryInterceptor>()));

// Cookie encryption keys live in the database, so sign-ins survive restarts and redeploys (free hosts restart often).
// Without a connection string (build-time OpenAPI generation, API tests) they stay in memory.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("BusinessTwin");
if (!string.IsNullOrEmpty(connectionString))
    dataProtection.PersistKeysToDbContext<AppDbContext>();

// Behind a hosting proxy (Render) TLS ends at the proxy, which forwards the original scheme in X-Forwarded-Proto.
// Trusting it lets HTTPS redirection and Secure cookies see the request as HTTPS. The container is only reachable
// through that proxy, and only the scheme is taken from the header (no client IP is used or stored).
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Authentication: ASP.NET Core Identity with an HTTP-only session cookie.
builder.Services.AddAuthorization();
builder.Services.AddIdentityApiEndpoints<AppUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 10;
        // Account lockout: the main defence against password guessing, per account and whatever the IP.
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddUserManager<AppUserManager>(); // a new password ends the account's other sessions
builder.Services.ConfigureApplicationCookie(options =>
{
    // Outside development the __Host- prefix makes the browser refuse the cookie unless it is Secure, has Path=/ and
    // no Domain, so a sibling site can never set or overwrite it.
    options.Cookie.Name = builder.Environment.IsDevelopment() ? "bt_session" : "__Host-bt_session";
    options.Cookie.Path = "/";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// Sign-in tickets live in the database (user_sessions), so the owner can see and sign out their devices.
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
    .Configure<SessionStore>((options, store) => options.SessionStore = store);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<OwnerScope>();

// JSON: money as decimal strings, enums as camelCase strings. Applied to controllers and minimal APIs alike.
void ConfigureJson(JsonSerializerOptions json)
{
    json.NumberHandling = JsonNumberHandling.Strict;
    // A missing field is an error, not a silent 0 (e.g. a baseline without wages), and null is refused where the
    // contract says the value is required.
    json.RespectRequiredConstructorParameters = true;
    json.RespectNullableAnnotations = true;
    json.Converters.Add(new DecimalStringConverter());
    json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
}
builder.Services.AddControllers().AddJsonOptions(o => ConfigureJson(o.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(o => ConfigureJson(o.SerializerOptions));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<InvalidScenarioHandler>();
builder.Services.AddExceptionHandler<EditConflict.Handler>();
builder.Services.AddAppRateLimiting(builder.Configuration);

// OpenAPI: the web app generates its TypeScript types from this document (also written at build time to api/openapi/).
builder.Services.AddOpenApi(options =>
{
    options.AddSchemaTransformer<DecimalAsStringSchemaTransformer>();
    // Paths in a fixed (alphabetical) order: endpoint order can differ between machines, and CI compares this file.
    options.AddDocumentTransformer((document, _, _) =>
    {
        var sorted = new Microsoft.OpenApi.OpenApiPaths();
        foreach (var (path, item) in document.Paths.OrderBy(p => p.Key, StringComparer.Ordinal)) sorted.Add(path, item);
        document.Paths = sorted;
        return Task.CompletedTask;
    });
});

// CORS only when the web app is served from another origin. In development Vite proxies /api, so none is needed.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

app.UseForwardedHeaders();
app.UseRequestTiming();
app.UseExceptionHandler();
app.UseRequestGuards();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseAuthentication();
// After authentication, so the global limit can count per signed-in owner.
app.UseRateLimiter();
app.UseAuthorization();

var auth = app.MapGroup("/api/auth").WithTags("Auth");
auth.MapIdentityApi<AppUser>()
    .HideDisabledIdentityEndpoints()
    .Add(endpoint =>
    {
        // Strict rate limit on the endpoints a password guesser would call (manage/info is read on every page load).
        var pattern = (endpoint as RouteEndpointBuilder)?.RoutePattern.RawText ?? "";
        if (pattern.EndsWith("login", StringComparison.OrdinalIgnoreCase) || pattern.EndsWith("register", StringComparison.OrdinalIgnoreCase))
            endpoint.Metadata.Add(new Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute(RateLimits.AuthPolicy));
    });
auth.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
{
    await signIn.SignOutAsync();
    return Results.NoContent();
}).RequireAuthorization();

// Deletes the account; the business, baseline and all scenarios go with it (cascade on businesses.owner_id).
// Asks for the password again, so a session left open on a shared computer cannot wipe the owner's data.
auth.MapDelete("/account", async ([FromBody] DeleteAccountRequest request, OwnerScope owner, UserManager<AppUser> users, SignInManager<AppUser> signIn) =>
{
    var user = await users.FindByIdAsync(owner.UserId);
    if (user is null) return Results.NotFound();

    if (await users.IsLockedOutAsync(user))
        return Results.Problem("Too many wrong attempts. Try again in a few minutes.", statusCode: StatusCodes.Status429TooManyRequests);
    if (string.IsNullOrEmpty(request.Password) || !await users.CheckPasswordAsync(user, request.Password))
    {
        await users.AccessFailedAsync(user);
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["password"] = ["This is not your current password."] });
    }

    var result = await users.DeleteAsync(user);
    if (!result.Succeeded)
        return Results.Problem(string.Join(" ", result.Errors.Select(e => e.Description)));

    await signIn.SignOutAsync();
    return Results.NoContent();
})
    .RequireAuthorization()
    .RequireRateLimiting(RateLimits.AuthPolicy)
    .Produces(StatusCodes.Status204NoContent)
    .ProducesValidationProblem();

// Readiness: includes a database round trip and how long it took (for the uptime monitor).
app.MapGet("/api/health", async (AppDbContext db, CancellationToken ct) =>
{
    var started = System.Diagnostics.Stopwatch.GetTimestamp();
    var up = await db.Database.CanConnectAsync(ct);
    var ms = (int)System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
    return up
        ? Results.Ok(new HealthDto("ok", "up", ms))
        : Results.Json(new HealthDto("degraded", "down", ms), statusCode: StatusCodes.Status503ServiceUnavailable);
})
    .WithTags("Health");

// Liveness only: does not touch the database. For the host's health checks and uptime pings, so they do not keep a
// serverless database (Neon) awake and use up its free compute hours.
app.MapGet("/api/health/live", () => Results.Ok(new HealthDto("ok", "not checked", null)))
    .WithTags("Health");

app.MapControllers();

app.Run();

record HealthDto(string Status, string Database, int? DatabaseMs);

/// <summary>Deleting the account asks for the password again.</summary>
record DeleteAccountRequest(string Password);

/// <summary>Entry point; public so the API tests can host the app in memory.</summary>
public partial class Program;
