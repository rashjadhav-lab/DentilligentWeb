using ClientPortal.Api.Models;
using ClientPortal.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ClientPortal.Tests.Database;

public class ClientMappingTests
{
    [Fact]
    public async Task ClientID_maps_to_correct_record_and_columns()
    {
        await using var db = DbContextFactory.Create();
        var c = await db.Clients.SingleAsync(x => x.ClientID == 1001);

        Assert.Equal("Active Client", c.Name);
        Assert.Equal(9800000001L, c.Phone);
        Assert.Equal("active@test.local", c.EmailAddress);
        Assert.Equal("Pune", c.City);
        Assert.Equal(11, c.ScannerID);
        Assert.True(c.IsActive);
        Assert.False(c.IsAdmin);
    }

    [Fact]
    public async Task Admin_and_inactive_flags_map_correctly()
    {
        await using var db = DbContextFactory.Create();
        Assert.True((await db.Clients.SingleAsync(x => x.ClientID == 1003)).IsAdmin);
        Assert.False((await db.Clients.SingleAsync(x => x.ClientID == 1002)).IsActive);
    }

    [Fact]
    public void Password_column_is_not_mapped()
    {
        using var db = DbContextFactory.Create();
        var entity = db.Model.FindEntityType(typeof(Client))!;
        Assert.DoesNotContain(entity.GetProperties(), p => p.GetColumnName() == "Password");
        Assert.Null(typeof(Client).GetProperty("Password"));
    }

    [Fact]
    public void ClientDetails_is_excluded_from_migrations()
    {
        using var db = DbContextFactory.Create();
        var model = db.GetService<IDesignTimeModel>().Model;
        var entity = model.FindEntityType(typeof(Client))!;
        Assert.Equal("ClientDetails", entity.GetTableName());
        Assert.True(entity.IsTableExcludedFromMigrations());
    }

    [Fact]
    public async Task Writing_to_ClientDetails_is_blocked()
    {
        await using var db = DbContextFactory.Create();
        var c = await db.Clients.AsTracking().SingleAsync(x => x.ClientID == 1001);
        db.Entry(c).Property(x => x.City).CurrentValue = "Hacked";

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Remove(c);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }
}
