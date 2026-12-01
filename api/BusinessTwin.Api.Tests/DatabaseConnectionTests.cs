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

        Assert.Equal("localhost", new NpgsqlConnectionStringBuilder(resolved).Host);
        Assert.Equal("local", new NpgsqlConnectionStringBuilder(resolved).Database);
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

    [Theory]
    [InlineData("\"postgresql://u:p@ep-x.neon.tech/db?sslmode=require\"")]
    [InlineData("  'postgresql://u:p@ep-x.neon.tech/db'  ")]
    public void Quotes_and_spaces_copied_from_an_env_file_are_ignored(string pasted) =>
        Assert.Equal("ep-x.neon.tech", new NpgsqlConnectionStringBuilder(DatabaseConnection.FromUrl(pasted)).Host);

    [Theory]
    [InlineData("DATABASE_URL_UNPOOLED=postgresql://u:secret-pw@ep-x.neon.tech/db")]
    [InlineData("Host=ep-x.neon.tech;Password=secret-pw")]
    public void A_value_that_is_not_a_url_fails_clearly_without_showing_it(string pasted)
    {
        var error = Assert.Throws<InvalidOperationException>(() => DatabaseConnection.FromUrl(pasted, "DATABASE_URL_UNPOOLED"));
        Assert.Contains("DATABASE_URL_UNPOOLED", error.Message);
        Assert.DoesNotContain("secret-pw", error.Message);
    }

    [Fact]
    public void The_pool_is_capped_unless_the_connection_string_sets_its_own_size()
    {
        var fromUrl = new NpgsqlConnectionStringBuilder(DatabaseConnection.Resolve(Config(new() { ["DATABASE_URL"] = "postgresql://u:p@ep-x.neon.tech/db" })));
        var fromConfig = new NpgsqlConnectionStringBuilder(DatabaseConnection.Resolve(Config(new() { ["ConnectionStrings:Default"] = "Host=localhost;Database=local" })));
        var own = new NpgsqlConnectionStringBuilder(DatabaseConnection.Resolve(Config(new() { ["ConnectionStrings:Default"] = "Host=localhost;Maximum Pool Size=7" })));

        Assert.Equal(DatabaseConnection.MaxPoolSize, fromUrl.MaxPoolSize);
        Assert.Equal(DatabaseConnection.MaxPoolSize, fromConfig.MaxPoolSize);
        Assert.Equal(7, own.MaxPoolSize);
    }

    [Fact]
    public void Without_any_setting_there_is_no_connection_string() =>
        Assert.Null(DatabaseConnection.Resolve(Config([])));
}
