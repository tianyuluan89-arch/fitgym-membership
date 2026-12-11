using FitGym.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FitGym.Tests
{
    /// <summary>
    /// Creates a throw-away SQLite database that lives in memory for the duration of a test.
    /// </summary>
    public static class TestDb
    {
        public static FitGymDbContext Create()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();

            var options = new DbContextOptionsBuilder<FitGymDbContext>()
                .UseSqlite(connection)
                .Options;

            var context = new FitGymDbContext(options);
            context.Database.EnsureCreated();
            return context;
        }
    }
}
