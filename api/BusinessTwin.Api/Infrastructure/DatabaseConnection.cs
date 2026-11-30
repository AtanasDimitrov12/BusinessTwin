using Npgsql;

namespace BusinessTwin.Api.Infrastructure;

/// <summary>
/// Finds the PostgreSQL connection string. <c>ConnectionStrings:Default</c> (Npgsql key=value format) wins, as used by
/// Docker Compose and user-secrets. Otherwise the URL that Neon provides is used (<c>neon env pull</c>, or the hosting
/// dashboard): <c>DATABASE_URL_UNPOOLED</c> first, a direct connection, which suits EF Core migrations and a single
/// small API instance; then <c>DATABASE_URL</c> (pooled).
/// </summary>
public static class DatabaseConnection
{
    public static string? Resolve(IConfiguration config)
    {
        var configured = config.GetConnectionString("Default");
        if (!string.IsNullOrWhiteSpace(configured)) return configured;

        var name = !string.IsNullOrWhiteSpace(config["DATABASE_URL_UNPOOLED"]) ? "DATABASE_URL_UNPOOLED" : "DATABASE_URL";
        var url = config[name];
        return string.IsNullOrWhiteSpace(url) ? null : FromUrl(url, name);
    }

    /// <summary>Converts <c>postgresql://user:password@host[:port]/database?sslmode=require…</c> to Npgsql format.</summary>
    public static string FromUrl(string url, string settingName = "DATABASE_URL")
    {
        // .env files quote values (DATABASE_URL="postgresql://…"), and the quotes easily get copied into a dashboard.
        url = url.Trim().Trim('"', '\'').Trim();

        // The message names the setting but never shows the value: it contains the database password.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("postgres" or "postgresql"))
            throw new InvalidOperationException(
                $"{settingName} is not a valid database URL. Paste only the value, starting with postgresql:// " +
                "(no quotes, no variable name).");

        var credentials = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port < 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = credentials.Length > 1 ? Uri.UnescapeDataString(credentials[1]) : null,
            // Hosted databases are reached over the internet: always encrypted, whatever the URL says.
            SslMode = SslMode.Require,
        };

        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        if (query["channel_binding"] == "require") builder.ChannelBinding = ChannelBinding.Require;

        return builder.ConnectionString;
    }
}
