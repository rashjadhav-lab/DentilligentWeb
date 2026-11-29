using ClientPortal.Api.Configuration;
using ClientPortal.Api.Data;
using ClientPortal.Tests.Database;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace ClientPortal.Tests.Infrastructure;

public static class DbContextFactory
{
    public static ApplicationDbContext Create()
    {
        var cs = new MySqlConnectionStringBuilder(TestDatabase.ConnectionString);
        var opts = new DatabaseOptions
        {
            Host = cs.Server, Port = cs.Port, Database = cs.Database, User = cs.UserID, Password = cs.Password,
        };
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySQL(opts.BuildConnectionString()).Options);
    }
}
