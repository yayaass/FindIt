using FindIt.Persistence.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FindIt.Tests.Support
{
    // A real relational database (SQLite in memory) for the unit tests, so transactions behave
    // like on SQL Server: SaveChanges commits all changes or rolls all of them back.
    public sealed class TestDb : IDisposable
    {
        public TestDb()
        {
            Connection = new SqliteConnection("DataSource=:memory:");
            Connection.Open();

            using FindItDbContext context = CreateContext();
            context.Database.EnsureCreated();
        }

        public SqliteConnection Connection { get; }

        public FindItDbContext CreateContext(params IInterceptor[] interceptors)
        {
            DbContextOptions<FindItDbContext> options = new DbContextOptionsBuilder<FindItDbContext>()
                .UseSqlite(Connection)
                .AddInterceptors(interceptors)
                .Options;

            return new FindItDbContext(options);
        }

        public void Dispose()
        {
            Connection.Dispose();
        }
    }
}
