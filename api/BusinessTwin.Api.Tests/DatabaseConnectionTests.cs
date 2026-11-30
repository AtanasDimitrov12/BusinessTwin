using BusinessTwin.Api.Infrastructure;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace BusinessTwin.Api.Tests;

public class DatabaseConnectionTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void A_neon_url_becomes_an_encrypted_npgsql_connection_string()
    {
        var cs = new NpgsqlConnectionStringBuilder(DatabaseConnection.FromUrl(
            "postgresql://owner:p%40ss@ep-sample-123.eu-central-1.aws.neon.tech/neondb?sslmode=require&channel_binding=require"));

        Assert.Equal("ep-sample-123.eu-central-1.aws.neon.tech", cs.Host);
        Assert.Equal(5432, cs.Port);
        Assert.Equal("neondb", cs.Database);
        Assert.Equal("owner", cs.Username);
        Assert.Equal("p@ss", cs.Password);
        Assert.Equal(SslMode.Require, cs.SslMode);
        Assert.Equal(ChannelBinding.Require, cs.ChannelBinding);
    }

    [Fact]
    public void The_configured_connection_string_wins_over_urls()
    {
        var resolved = DatabaseConnection.Resolve(Config(new()
        {
            ["ConnectionStrings:Default"] = "Host=localhost;Database=local",
            ["DATABASE_URL"] = "postgresql://u:p@remote/db",
        }));

        Assert.Equal("Host=localhost;Database=local", resolved);
    }

    [Fact]
    public void The_direct_url_is_preferred_over_the_pooled_one()
    {
        var resolved = DatabaseConnection.Resolve(Config(new()
        {
            ["DATABASE_URL"] = "postgresql://u:p@ep-x-pooler.neon.tech/db",
            ["DATABASE_URL_UNPOOLED"] = "postgresql://u:p@ep-x.neon.tech/db",
        }));

        Assert.Equal("ep-x.neon.tech", new NpgsqlConnectionStringBuilder(resolved).Host);
    }

    [Fact]
    public void Without_any_setting_there_is_no_connection_string() =>
        Assert.Null(DatabaseConnection.Resolve(Config([])));
}
