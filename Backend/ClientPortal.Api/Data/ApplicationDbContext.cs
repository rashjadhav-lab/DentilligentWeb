using ClientPortal.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ClientPortal.Api.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    /// <summary>Existing production table. Read-only for the portal.</summary>
    public DbSet<Client> Clients => Set<Client>();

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
