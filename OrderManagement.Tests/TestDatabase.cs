
using Microsoft.EntityFrameworkCore;
using order_management_api.Data;

namespace OrderManagement.Tests;

public class TestDatabase
{
    public static AppDbContext CreateContext()
    {
        var connectionString = ConnectionString;

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new AppDbContext(options);
    }

    private static readonly string ConnectionString =
    Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")
    ?? throw new InvalidOperationException(
        "TEST_DB_CONNECTION environment variable is not configured."
    );
}
