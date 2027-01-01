using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;

namespace SnookerClubApi.Infrastructure;

/// <summary>Opens connections to the club database.</summary>
public class ConnectionFactory(IConfiguration configuration)
{
    public string ConnectionString { get; } = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

    public SqlConnection Create() => new(ConnectionString);
}

/// <summary>
/// One database connection per web request. Everything run inside <see cref="InTransaction{T}"/>,
/// in any repository, commits or rolls back together.
/// </summary>
public sealed class Db(ConnectionFactory factory) : IAsyncDisposable
{
    private SqlConnection? _connection;
    private DbTransaction? _transaction;

    private async Task<SqlConnection> Open()
    {
        if (_connection is null)
        {
            _connection = factory.Create();
            await _connection.OpenAsync();
        }
        return _connection;
    }

    public async Task<List<T>> Query<T>(string sql, object? args = null) =>
        (await (await Open()).QueryAsync<T>(sql, args, _transaction)).AsList();

    public async Task<T?> First<T>(string sql, object? args = null) =>
        await (await Open()).QueryFirstOrDefaultAsync<T>(sql, args, _transaction);

    public async Task<int> Execute(string sql, object? args = null) =>
        await (await Open()).ExecuteAsync(sql, args, _transaction);

    /// <summary>Runs an INSERT and returns the new id.</summary>
    public async Task<int> Insert(string sql, object? args = null) =>
        await (await Open()).QuerySingleAsync<int>(sql + "; SELECT CAST(SCOPE_IDENTITY() AS INT);", args, _transaction);

    public async Task<T> InTransaction<T>(Func<Task<T>> work)
    {
        if (_transaction is not null) return await work(); // already inside one
        _transaction = await (await Open()).BeginTransactionAsync();
        try
        {
            var result = await work();
            await _transaction.CommitAsync();
            return result;
        }
        finally
        {
            await _transaction.DisposeAsync(); // rolls back if not committed
            _transaction = null;
        }
    }

    public Task InTransaction(Func<Task> work) => InTransaction(async () => { await work(); return true; });

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null) await _connection.DisposeAsync();
    }
}
