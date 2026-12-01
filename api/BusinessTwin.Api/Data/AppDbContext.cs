using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BusinessTwin.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser>(options), IDataProtectionKeyContext
{
    private const string Money = "numeric(14,2)";
    private const string Quantity = "numeric(12,4)";

    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<Baseline> Baselines => Set<Baseline>();
    public DbSet<Scenario> Scenarios => Set<Scenario>();
    public DbSet<ScenarioChange> Changes => Set<ScenarioChange>();
    public DbSet<ChangeEstimate> Estimates => Set<ChangeEstimate>();
    public DbSet<UserSession> Sessions => Set<UserSession>();

    /// <summary>
    /// ASP.NET Core Data Protection keys (they encrypt the session cookie). Kept in the database so a restarted or
    /// redeployed container can still read cookies it issued before; otherwise every restart signs everyone out.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>().ToTable("users");
        builder.Entity<IdentityRole>().ToTable("roles");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("role_claims");
        builder.Entity<IdentityUserClaim<string>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("user_logins");
        builder.Entity<IdentityUserRole<string>>().ToTable("user_roles");
        builder.Entity<IdentityUserToken<string>>().ToTable("user_tokens");

        // SQLite (API tests only) cannot compare or sort DateTimeOffset columns; store them as sortable numbers there.
        // PostgreSQL keeps timestamptz. https://learn.microsoft.com/en-us/ef/core/providers/sqlite/limitations
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            foreach (var property in builder.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
                         .Where(p => p.ClrType == typeof(DateTimeOffset) || p.ClrType == typeof(DateTimeOffset?)))
                property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.DateTimeOffsetToBinaryConverter());

        builder.Entity<UserSession>(e =>
        {
            e.ToTable("user_sessions");
            e.HasIndex(x => x.Key).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Key).HasMaxLength(64);
            e.Property(x => x.Device).HasMaxLength(60);
        });

        builder.Entity<Business>(e =>
        {
            e.ToTable("businesses");
            e.HasIndex(b => b.OwnerId).IsUnique(); // one business per owner in the PoC
            e.HasOne(b => b.Owner).WithMany().HasForeignKey(b => b.OwnerId).OnDelete(DeleteBehavior.Cascade);
            e.Property(b => b.Name).HasMaxLength(100);
            e.Property(b => b.BusinessType).HasMaxLength(30);
            e.Property(b => b.Version).IsConcurrencyToken();
        });

        builder.Entity<Baseline>(e =>
        {
            e.ToTable("baselines");
            e.HasIndex(b => b.BusinessId).IsUnique();
            e.HasOne(b => b.Business).WithOne(b => b.Baseline)
                .HasForeignKey<Baseline>(b => b.BusinessId).OnDelete(DeleteBehavior.Cascade);
            e.Property(b => b.VisitsPerMonth).HasColumnType(Quantity);
            e.Property(b => b.AveragePrice).HasColumnType(Money);
            e.Property(b => b.CostPerService).HasColumnType(Money);
            e.Property(b => b.StaffHoursPerMonth).HasColumnType(Quantity);
            e.Property(b => b.ServiceTimeHours).HasColumnType(Quantity);
            e.Property(b => b.WagesPerMonth).HasColumnType(Money);
            e.Property(b => b.OtherFixedCostsPerMonth).HasColumnType(Money);
            e.Property(b => b.CashOnHand).HasColumnType(Money);
            e.Property(b => b.InputSources).HasJsonbConversion();
            e.Property(b => b.Version).IsConcurrencyToken();
        });

        builder.Entity<Scenario>(e =>
        {
            e.ToTable("scenarios");
            e.HasOne(s => s.Baseline).WithMany(b => b.Scenarios).OnDelete(DeleteBehavior.Cascade);
            e.Property(s => s.Name).HasMaxLength(100);
            e.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(s => s.Version).IsConcurrencyToken();
        });

        builder.Entity<ScenarioChange>(e =>
        {
            e.ToTable("changes");
            e.HasOne(c => c.Scenario).WithMany(s => s.Changes).OnDelete(DeleteBehavior.Cascade);
            e.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(c => c.Parameters).HasJsonbConversion();
        });

        builder.Entity<ChangeEstimate>(e =>
        {
            e.ToTable("estimates");
            e.HasOne(x => x.Change).WithMany(c => c.Estimates).HasForeignKey(x => x.ChangeId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ChangeId, x.Field }).IsUnique();
            e.Property(x => x.Field).HasMaxLength(50);
            e.Property(x => x.Pessimistic).HasColumnType(Quantity);
            e.Property(x => x.Expected).HasColumnType(Quantity);
            e.Property(x => x.Optimistic).HasColumnType(Quantity);
        });
    }
}

internal static class JsonbPropertyExtensions
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Stores a dictionary as a jsonb column.</summary>
    public static PropertyBuilder<Dictionary<string, TValue>> HasJsonbConversion<TValue>(
        this PropertyBuilder<Dictionary<string, TValue>> property)
    {
        property.HasConversion(
                v => JsonSerializer.Serialize(v, Options),
                v => JsonSerializer.Deserialize<Dictionary<string, TValue>>(v, Options) ?? new(),
                new ValueComparer<Dictionary<string, TValue>>(
                    (a, b) => JsonSerializer.Serialize(a, Options) == JsonSerializer.Serialize(b, Options),
                    v => JsonSerializer.Serialize(v, Options).GetHashCode(),
                    v => new Dictionary<string, TValue>(v)))
            .HasColumnType("jsonb");
        return property;
    }
}
