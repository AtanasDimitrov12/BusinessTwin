using System.Net.Http.Json;
using BusinessTwin.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace BusinessTwin.Api.Tests;

/// <summary>
/// The real API in memory. By default on an in-memory SQLite database, so the tests need no database server.
/// With the environment variable <c>BT_TEST_POSTGRES</c> set to a PostgreSQL server connection string
/// (for example <c>Host=localhost;Port=5432;Username=postgres;Password=…</c>), each factory creates its own empty
/// database, builds it with the real EF Core migrations, and drops it afterwards. CI runs the whole suite both ways:
/// SQLite for speed, PostgreSQL for what SQLite cannot show (migrations, numeric, jsonb, concurrency on a real server).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public static readonly string? PostgresServer = Environment.GetEnvironmentVariable("BT_TEST_POSTGRES");
    public static bool OnPostgres => !string.IsNullOrWhiteSpace(PostgresServer);

    private readonly SqliteConnection? sqlite;
    private readonly string? postgres;
    private bool created;

    public ApiFactory()
    {
        if (OnPostgres)
        {
            // Same pool limit as production (DatabaseConnection), so concurrency tests see what the live API does.
            postgres = BusinessTwin.Api.Infrastructure.DatabaseConnection.WithPoolLimit(
                new NpgsqlConnectionStringBuilder(PostgresServer) { Database = $"bt_test_{Guid.NewGuid():N}" }.ConnectionString);
        }
        else
        {
            sqlite = new SqliteConnection("DataSource=:memory:");
            sqlite.Open();
        }
    }

    /// <summary>
    /// Configuration for the app under test. Rate limits are generous here because the tests sign in many owners from
    /// one address; <c>RateLimitTests</c> uses a factory with the real limits.
    /// </summary>
    protected virtual Dictionary<string, string?> Settings => new()
    {
        ["RateLimiting:AuthPerMinute"] = "100000",
        ["RateLimiting:ApiPerMinute"] = "100000",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        foreach (var (key, value) in Settings) builder.UseSetting(key, value);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o =>
            {
                if (postgres is not null) o.UseNpgsql(postgres);
                else o.UseSqlite(sqlite!);
                o.UseSnakeCaseNamingConvention();
            });
        });
    }

    public const string Password = "Correct-horse-1";

    /// <summary>A client with its own cookie jar, signed in as a new owner.</summary>
    public async Task<HttpClient> SignedInClientAsync(string email, string? userAgent = null)
    {
        EnsureDatabase();
        var client = NewClient(userAgent);
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password })).EnsureSuccessStatusCode();
        await SignInAsync(client, email);
        return client;
    }

    /// <summary>The same owner signing in on another device: a new client with its own cookie jar.</summary>
    public async Task<HttpClient> AnotherDeviceAsync(string email, string? userAgent = null)
    {
        var client = NewClient(userAgent);
        await SignInAsync(client, email);
        return client;
    }

    private HttpClient NewClient(string? userAgent)
    {
        // https, because the session cookie is Secure outside development.
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        if (userAgent is not null) client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        return client;
    }

    private static async Task SignInAsync(HttpClient client, string email) =>
        (await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password = Password })).EnsureSuccessStatusCode();

    /// <summary>A database context outside any request; dispose the returned scope when done.</summary>
    public (IServiceScope Scope, AppDbContext Db) NewDbContext()
    {
        var scope = Services.CreateScope();
        return (scope, scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Deletes the signed-in owner's account (the API asks for the password again).</summary>
    public static Task<HttpResponseMessage> DeleteAccountAsync(HttpClient client, string password = Password) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/auth/account") { Content = JsonContent.Create(new { password }) });

    public void EnsureDatabase()
    {
        if (created) return;
        var (scope, db) = NewDbContext();
        using (scope)
        {
            // PostgreSQL: the real migrations, so a broken migration fails the tests. SQLite: built from the model.
            if (postgres is not null) db.Database.Migrate();
            else db.Database.EnsureCreated();
        }
        created = true;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        sqlite?.Dispose();
        if (postgres is not null && created)
        {
            NpgsqlConnection.ClearAllPools();
            using var admin = new NpgsqlConnection(PostgresServer);
            admin.Open();
            using var drop = admin.CreateCommand();
            drop.CommandText = $"DROP DATABASE IF EXISTS \"{new NpgsqlConnectionStringBuilder(postgres).Database}\" WITH (FORCE)";
            drop.ExecuteNonQuery();
        }
    }
}

/// <summary>
/// A test that only means something on a real PostgreSQL server (for example many requests at once: the in-memory SQLite
/// test database is a single connection). Reported as skipped, not passed, when BT_TEST_POSTGRES is not set.
/// </summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (!ApiFactory.OnPostgres) Skip = "Needs PostgreSQL: set BT_TEST_POSTGRES (CI runs this in the api-postgres job).";
    }
}
