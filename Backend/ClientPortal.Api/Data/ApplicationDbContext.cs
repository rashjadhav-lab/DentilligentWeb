using ClientPortal.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ClientPortal.Api.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    /// <summary>Existing production table. Read-only for the portal.</summary>
    public DbSet<Client> Clients => Set<Client>();

    /// <summary>Portal-owned. Created by migrations.</summary>
    public DbSet<ClientOtp> ClientOtps => Set<ClientOtp>();

    /// <summary>Portal-owned. Created by migrations.</summary>
    public DbSet<ClientSession> ClientSessions => Set<ClientSession>();

    /// <summary>All portal timestamps are stored and returned as UTC (the server time zone is SYSTEM).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        builder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Client>(e =>
        {
            // Existing table: never created, altered or dropped by migrations.
            e.ToTable("ClientDetails", t => t.ExcludeFromMigrations());
            e.HasKey(c => c.ClientID);
            e.Property(c => c.ClientID).HasColumnName("ClientID").ValueGeneratedOnAdd();
            e.Property(c => c.Name).HasColumnName("Name");
            e.Property(c => c.Phone).HasColumnName("Phone");
            e.Property(c => c.Address).HasColumnName("Address");
            e.Property(c => c.EmailAddress).HasColumnName("EmailAddress").IsRequired();
            e.Property(c => c.IsAdmin).HasColumnName("IsAdmin");
            e.Property(c => c.IsActive).HasColumnName("IsActive");
            e.Property(c => c.StateCode).HasColumnName("StateCode");
            e.Property(c => c.City).HasColumnName("City");
            e.Property(c => c.ScannerID).HasColumnName("ScannerID");
            e.Property(c => c.OtherPhone).HasColumnName("OtherPhone");
            e.Property(c => c.LoginTypesID).HasColumnName("LoginTypesID");
            e.Property(c => c.Area).HasColumnName("Area");
            e.Property(c => c.IsContinue).HasColumnName("IsContinue");
        });

        // No foreign keys: production ClientDetails is MyISAM, which cannot be referenced.
        modelBuilder.Entity<ClientOtp>(e =>
        {
            e.ToTable("ClientOTP");
            e.HasKey(o => o.OTPID);
            e.Property(o => o.RequestId).HasMaxLength(32).IsFixedLength().IsUnicode(false).IsRequired();
            e.HasIndex(o => o.RequestId).IsUnique();
            e.Property(o => o.EmailHash).HasColumnType("binary(32)").IsRequired();
            e.Property(o => o.OTPHash).HasColumnType("binary(32)").IsRequired();
            e.Property(o => o.CreatedAt).HasColumnType("datetime(6)");
            e.Property(o => o.ExpiresAt).HasColumnType("datetime(6)");
            e.Property(o => o.InvalidatedAt).HasColumnType("datetime(6)");
            e.Property(o => o.RequestIp).HasMaxLength(45);
            e.HasIndex(o => new { o.EmailHash, o.CreatedAt });
            e.HasIndex(o => o.ClientID);
            e.HasIndex(o => o.ExpiresAt);
        });

        modelBuilder.Entity<ClientSession>(e =>
        {
            e.ToTable("ClientSession");
            e.HasKey(s => s.SessionId);
            e.Property(s => s.SessionId).HasMaxLength(36).IsFixedLength().IsUnicode(false);
            e.Property(s => s.CreatedAt).HasColumnType("datetime(6)");
            e.Property(s => s.ExpiresAt).HasColumnType("datetime(6)");
            e.Property(s => s.RevokedAt).HasColumnType("datetime(6)");
            e.Property(s => s.IpAddress).HasMaxLength(45);
            e.Property(s => s.UserAgent).HasMaxLength(255);
            e.HasIndex(s => s.ClientID);
            e.HasIndex(s => s.ExpiresAt);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardReadOnlyTables();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        GuardReadOnlyTables();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    /// <summary>Second line of defence (after DB grants): the portal must never write ClientDetails.</summary>
    private void GuardReadOnlyTables()
    {
        var violations = ChangeTracker.Entries<Client>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        if (violations.Count > 0)
            throw new InvalidOperationException("ClientDetails is read-only for the client portal.");
    }
}

public sealed class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
    v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

public sealed class NullableUtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>(
    v => v == null ? v : (v.Value.Kind == DateTimeKind.Utc ? v : v.Value.ToUniversalTime()),
    v => v == null ? v : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));
