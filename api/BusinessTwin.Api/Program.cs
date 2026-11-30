using System.Text.Json;
using System.Text.Json.Serialization;
using BusinessTwin.Api.Data;
using BusinessTwin.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Database: connection string comes from configuration (ConnectionStrings__Default, or Neon's DATABASE_URL_UNPOOLED /
// DATABASE_URL), never the repo. See DatabaseConnection.
var connectionString = DatabaseConnection.Resolve(builder.Configuration);
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(connectionString)
    .UseSnakeCaseNamingConvention());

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
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddUserManager<AppUserManager>(); // a new password ends the account's other sessions
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "bt_session";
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
    json.Converters.Add(new DecimalStringConverter());
    json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
}
builder.Services.AddControllers().AddJsonOptions(o => ConfigureJson(o.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(o => ConfigureJson(o.SerializerOptions));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<InvalidScenarioHandler>();
builder.Services.AddExceptionHandler<EditConflict.Handler>();

// OpenAPI: the web app generates its TypeScript types from this document (also written at build time to api/openapi/).
builder.Services.AddOpenApi(options => options.AddSchemaTransformer<DecimalAsStringSchemaTransformer>());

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
app.UseExceptionHandler();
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
app.UseAuthorization();

var auth = app.MapGroup("/api/auth").WithTags("Auth");
auth.MapIdentityApi<AppUser>();
auth.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
{
    await signIn.SignOutAsync();
    return Results.NoContent();
}).RequireAuthorization();

// Deletes the account; the business, baseline and all scenarios go with it (cascade on businesses.owner_id).
auth.MapDelete("/account", async (OwnerScope owner, UserManager<AppUser> users, SignInManager<AppUser> signIn) =>
{
    var user = await users.FindByIdAsync(owner.UserId);
    if (user is null) return Results.NotFound();

    var result = await users.DeleteAsync(user);
    if (!result.Succeeded)
        return Results.Problem(string.Join(" ", result.Errors.Select(e => e.Description)));

    await signIn.SignOutAsync();
    return Results.NoContent();
}).RequireAuthorization();

app.MapGet("/api/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new HealthDto("ok", "up"))
        : Results.Json(new HealthDto("degraded", "down"), statusCode: StatusCodes.Status503ServiceUnavailable))
    .WithTags("Health");

// Liveness only: does not touch the database. For the host's health checks and uptime pings, so they do not keep a
// serverless database (Neon) awake and use up its free compute hours.
app.MapGet("/api/health/live", () => Results.Ok(new HealthDto("ok", "not checked")))
    .WithTags("Health");

app.MapControllers();

app.Run();

record HealthDto(string Status, string Database);

/// <summary>Entry point; public so the API tests can host the app in memory.</summary>
public partial class Program;
