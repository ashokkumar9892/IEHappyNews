using IEHappyNews.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IEHappyNews.Infrastructure.Provisioning;

/// <summary>
/// Copies this application's data into its own schema inside a database that belongs to another application.
/// Everything on the target happens in one transaction: it either all succeeds or the target is left untouched.
/// The source database is only read.
/// </summary>
public static class SharedDatabaseMover
{
    public sealed record Result(IReadOnlyList<(string Table, long Rows)> Tables);

    public static async Task<Result> MoveAsync(string sourceConnection, string targetConnection, string schemaName,
        string? appUser = null, string? appPassword = null, CancellationToken ct = default)
    {
        var schema = new DatabaseSchema(schemaName).Name ?? throw new InvalidOperationException("A schema name is required.");
        if (schema.Equals("dbo", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Choose a schema other than dbo.");

        await using var model = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(targetConnection).Options, null, new DatabaseSchema(schema));
        var tables = model.Model.GetRelationalModel().Tables.Select(t => (t.Name, Columns: t.Columns.Select(c => c.Name).ToList())).OrderBy(t => t.Name).ToList();

        await using var source = new SqlConnection(sourceConnection);
        await using var target = new SqlConnection(targetConnection);
        await source.OpenAsync(ct);
        await target.OpenAsync(ct);
        if (string.Equals(source.Database, target.Database, StringComparison.OrdinalIgnoreCase) && string.Equals(source.DataSource, target.DataSource, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The source and target are the same database.");
        if (target.Database.Equals("master", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("The target cannot be master.");
        if (await ScalarAsync(source, null, "SELECT COUNT(*) FROM sys.tables WHERE schema_id = SCHEMA_ID('dbo') AND name IN ('Sites', 'NewsStories', 'StorySubmissions')", ct) != 3)
            throw new InvalidOperationException($"'{source.Database}' does not look like an IE Happy News database.");
        if (await ScalarAsync(target, null, $"SELECT COUNT(*) FROM sys.schemas WHERE name = N'{schema}'", ct) != 0)
            throw new InvalidOperationException($"'{target.Database}' already has a schema named {schema}. Nothing was changed.");

        await using var tx = (SqlTransaction)await target.BeginTransactionAsync(ct);
        foreach (var batch in model.Database.GenerateCreateScript().Split(["\r\nGO\r\n", "\nGO\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            var sql = batch.Trim();
            if (sql.Length > 0 && sql != "GO") await ExecuteAsync(target, tx, sql, ct);
        }

        var copied = new List<(string, long)>();
        foreach (var (name, columns) in tables)
        {
            var list = string.Join(", ", columns.Select(c => $"[{c}]"));
            var expected = await ScalarAsync(source, null, $"SELECT COUNT_BIG(*) FROM [dbo].[{name}]", ct);
            await using (var read = new SqlCommand($"SELECT {list} FROM [dbo].[{name}]", source) { CommandTimeout = 300 })
            await using (var reader = await read.ExecuteReaderAsync(ct))
            using (var bulk = new SqlBulkCopy(target, SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.KeepNulls, tx)
                { DestinationTableName = $"[{schema}].[{name}]", BulkCopyTimeout = 300 })
            {
                foreach (var c in columns) bulk.ColumnMappings.Add(c, c);
                await bulk.WriteToServerAsync(reader, ct);
            }
            // Bulk copy does not check foreign keys; check them now, for every row.
            await ExecuteAsync(target, tx, $"ALTER TABLE [{schema}].[{name}] WITH NOCHECK CHECK CONSTRAINT ALL", ct);
            var actual = await ScalarAsync(target, tx, $"SELECT COUNT_BIG(*) FROM [{schema}].[{name}]", ct);
            if (actual != expected) throw new InvalidOperationException($"{name}: copied {actual} of {expected} rows. Is the website still being used? Nothing was changed.");
            copied.Add((name, actual));
        }
        foreach (var (name, _) in tables) await ExecuteAsync(target, tx, $"ALTER TABLE [{schema}].[{name}] WITH CHECK CHECK CONSTRAINT ALL", ct);

        if (!string.IsNullOrEmpty(appUser))
        {
            if (string.IsNullOrEmpty(appPassword)) throw new InvalidOperationException("A password is needed for the application login.");
            var user = new DatabaseSchema(appUser).Name!; // same rules: letters, digits and underscores
            await ExecuteAsync(target, tx, $"CREATE USER [{user}] WITH PASSWORD = N'{appPassword.Replace("'", "''")}', DEFAULT_SCHEMA = [{schema}]", ct);
            // This schema only: the login cannot read or change the other application's tables.
            await ExecuteAsync(target, tx, $"GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[{schema}] TO [{user}]", ct);
        }
        await tx.CommitAsync(ct);
        return new Result(copied);
    }

    private static async Task ExecuteAsync(SqlConnection c, SqlTransaction tx, string sql, CancellationToken ct)
    {
        await using var cmd = new SqlCommand(sql, c, tx) { CommandTimeout = 300 };
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<long> ScalarAsync(SqlConnection c, SqlTransaction? tx, string sql, CancellationToken ct)
    {
        await using var cmd = new SqlCommand(sql, c, tx) { CommandTimeout = 300 };
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
    }
}
