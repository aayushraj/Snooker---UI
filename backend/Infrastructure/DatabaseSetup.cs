using System.Reflection;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;

namespace SnookerClubApi.Infrastructure;

/// <summary>Creates the database on first run and applies new numbered scripts from the Database folder.</summary>
public partial class DatabaseSetup(ConnectionFactory factory, ILogger<DatabaseSetup> logger)
{
    public async Task Run()
    {
        await CreateDatabase();

        await using var connection = factory.Create();
        await connection.OpenAsync();
        await CheckDatabaseIsOurs(connection);

        var applied = (await connection.QueryAsync<string>("SELECT ScriptName FROM SchemaVersions")).ToHashSet();
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var script in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".sql")).Order())
        {
            if (applied.Contains(script)) continue;
            using var reader = new StreamReader(assembly.GetManifestResourceStream(script)!);
            var sql = await reader.ReadToEndAsync();

            await using var transaction = await connection.BeginTransactionAsync();
            foreach (var batch in GoLine().Split(sql).Where(b => !string.IsNullOrWhiteSpace(b)))
                await connection.ExecuteAsync(batch, transaction: transaction, commandTimeout: 120);
            await connection.ExecuteAsync("INSERT INTO SchemaVersions (ScriptName) VALUES (@script)", new { script }, transaction);
            await transaction.CommitAsync();
            logger.LogInformation("Applied database script {Script}", script);
        }
    }

    private async Task CreateDatabase()
    {
        var builder = new SqlConnectionStringBuilder(factory.ConnectionString);
        var name = builder.InitialCatalog;
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("The connection string must name a database.");
        builder.InitialCatalog = "master";
        await using var master = new SqlConnection(builder.ConnectionString);
        await master.OpenAsync();
        await master.ExecuteAsync(
            "IF DB_ID(@name) IS NULL BEGIN DECLARE @sql NVARCHAR(400) = N'CREATE DATABASE ' + QUOTENAME(@name); EXEC (@sql); END",
            new { name });
    }

    /// <summary>Refuses to run against a database that holds something else, such as the previous version's data.</summary>
    private static async Task CheckDatabaseIsOurs(SqlConnection connection)
    {
        if (await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE name = 'SchemaVersions'") > 0) return;
        if (await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.tables") > 0)
            throw new InvalidOperationException(
                $"Database '{connection.Database}' already contains other tables. Use a new database name in the connection string.");
        await connection.ExecuteAsync(
            "CREATE TABLE SchemaVersions (ScriptName VARCHAR(100) NOT NULL PRIMARY KEY, AppliedDate DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME())");
    }

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex GoLine();
}
