using IEHappyNews.Core;
using IEHappyNews.Infrastructure.Data;
using IEHappyNews.Infrastructure.Provisioning;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IEHappyNews.Tests;

/// <summary>Moves the data into a database that already has another application's tables, some with the same names.</summary>
[Collection("api")]
public class SharedDatabaseTests(ApiFactory f)
{
    private const string Other = "IEHappyNews_Shared_Tests";

    private static async Task RunAsync(string connection, string sql)
    {
        await using var c = new SqlConnection(connection);
        await c.OpenAsync();
        await using var cmd = new SqlCommand(sql, c);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<int> CountAsync(string connection, string sql)
    {
        await using var c = new SqlConnection(connection);
        await c.OpenAsync();
        await using var cmd = new SqlCommand(sql, c);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Data_moves_into_its_own_schema_and_the_other_application_is_untouched()
    {
        using var scope = f.Services.CreateScope();
        var source = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        string For(string db) => new SqlConnectionStringBuilder(source) { InitialCatalog = db }.ConnectionString;
        var target = For(Other);
        var drop = $"IF DB_ID(N'{Other}') IS NOT NULL BEGIN ALTER DATABASE [{Other}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{Other}]; END";
        await RunAsync(For("master"), drop);
        await RunAsync(For("master"), $"CREATE DATABASE [{Other}]");
        try
        {
            await RunAsync(target, "CREATE TABLE dbo.AspNetUsers (Id int PRIMARY KEY, Name nvarchar(50)); INSERT dbo.AspNetUsers VALUES (1, N'Other app user'); CREATE TABLE dbo.Categories (Id int)");

            // A failure part-way through (a login name that is not allowed) leaves nothing behind.
            await Assert.ThrowsAnyAsync<Exception>(() => SharedDatabaseMover.MoveAsync(source, target, "iehn", "bad name]", "Some-Password-1"));
            Assert.Equal(0, await CountAsync(target, "SELECT COUNT(*) FROM sys.schemas WHERE name = 'iehn'"));

            var result = await SharedDatabaseMover.MoveAsync(source, target, "iehn");
            Assert.True(result.Tables.Single(t => t.Table == "NewsStories").Rows >= 36);
            Assert.Equal(0, await CountAsync(target, "SELECT COUNT(*) FROM sys.foreign_keys WHERE is_not_trusted = 1"));
            Assert.Equal(1, await CountAsync(target, "SELECT COUNT(*) FROM dbo.AspNetUsers WHERE Name = N'Other app user'"));
            Assert.Equal(2, await CountAsync(target, "SELECT COUNT(*) FROM sys.tables WHERE schema_id = SCHEMA_ID('dbo')"));

            // A second run is refused instead of duplicating data.
            await Assert.ThrowsAsync<InvalidOperationException>(() => SharedDatabaseMover.MoveAsync(source, target, "iehn"));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await RunAsync(For("master"), drop);
        }
    }

    [Theory]
    [InlineData("a b")]
    [InlineData("x];DROP TABLE y--")]
    [InlineData("1abc")]
    public void Unsafe_schema_names_are_refused(string name) => Assert.Throws<InvalidOperationException>(() => new DatabaseSchema(name));
}
