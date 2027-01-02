using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace SnookerClubApi.Tests;

/// <summary>
/// A fresh club in its own temporary database, dropped afterwards.
/// Needs a SQL Server: set SNOOKER_TEST_SQL to a connection string without a database name.
/// </summary>
public class Club : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly string SqlServer = Environment.GetEnvironmentVariable("SNOOKER_TEST_SQL")
        ?? throw new InvalidOperationException("Set SNOOKER_TEST_SQL to a SQL Server connection string to run these tests.");

    private readonly string _database = "SnookerTest_" + Guid.NewGuid().ToString("N");
    public const string Password = "correct horse";
    public HttpClient Admin { get; private set; } = null!;
    private int _number;

    private string ConnectionString => new SqlConnectionStringBuilder(SqlServer) { InitialCatalog = _database }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("RateLimits:LoginPerMinute", "10000");
        builder.ConfigureServices(s => s.AddSingleton<IStartupFilter, LocalAddress>());
    }

    /// <summary>The test server has no network address; pretend the caller is the club PC.</summary>
    private class LocalAddress : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, go) => { context.Connection.RemoteIpAddress = IPAddress.Loopback; return go(); });
            next(app);
        };
    }

    public async Task InitializeAsync()
    {
        Admin = CreateClient();
        await Admin.Post("/api/setup", new { username = "boss", fullName = "Big Boss", password = Password });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        SqlConnection.ClearAllPools();
        await using var c = new SqlConnection(SqlServer);
        await c.ExecuteAsync($"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}]");
    }

    public async Task<int> Sql(string sql, object? args = null)
    {
        await using var c = new SqlConnection(ConnectionString);
        return await c.ExecuteAsync(sql, args);
    }

    public async Task<T?> Scalar<T>(string sql, object? args = null)
    {
        await using var c = new SqlConnection(ConnectionString);
        return await c.ExecuteScalarAsync<T>(sql, args);
    }

    /// <summary>A new table at 5.00 a minute with a 30 minute minimum.</summary>
    public async Task<(int Id, string Qr)> NewTable(object? rate = null)
    {
        var number = $"T{Interlocked.Increment(ref _number)}";
        await Admin.Post("/api/config/rates", rate ?? new { rateName = number, ratePerMinute = 5, minimumType = 1, minimumMinutes = 30, minimumAmount = 0 });
        var rateId = await Scalar<int>("SELECT MAX(TableRateId) FROM TableRates");
        var id = (await Admin.Post("/api/config/tables", new { tableNumber = number, tableRateId = rateId, status = 1 })).GetInt32();
        return (id, (await Scalar<string>("SELECT QrCode FROM SnookerTables WHERE TableId = @id", new { id }))!);
    }

    public async Task<JsonElement> BoardTable(int tableId) =>
        (await Admin.Get("/api/board")).GetProperty("tables").EnumerateArray().Single(t => t.Int("tableId") == tableId);

    public Task PretendStarted(int sessionId, int minutesAgo) =>
        Sql("UPDATE TableSessions SET StartTime = DATEADD(MINUTE, -@minutesAgo, StartTime) WHERE SessionId = @sessionId", new { sessionId, minutesAgo });

    /// <summary>Creates a user with the role and returns a client logged in with their own new password.</summary>
    public async Task<HttpClient> LogInAs(string role, string username)
    {
        var roleId = await Scalar<int>("SELECT RoleId FROM Roles WHERE RoleName = @role", new { role });
        await Admin.Post("/api/users", new { username, fullName = username, roleId, password = "temporary1", status = 1 });
        var client = CreateClient();
        await client.Post("/api/login", new { username, password = "temporary1" });
        await client.Post("/api/me/password", new { currentPassword = "temporary1", newPassword = Password });
        return client;
    }
}

public static class Http
{
    public static Task<JsonElement> Get(this HttpClient client, string url) => Read(client.GetAsync(url));
    public static Task<JsonElement> Post(this HttpClient client, string url, object? body = null) => Read(client.PostAsJsonAsync(url, body ?? new { }));
    public static Task<JsonElement> Delete(this HttpClient client, string url) => Read(client.DeleteAsync(url));
    public static Task<JsonElement> Put(this HttpClient client, string url, object body) => Read(client.PutAsJsonAsync(url, body));

    private static async Task<JsonElement> Read(Task<HttpResponseMessage> call)
    {
        var response = await call;
        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"{(int)response.StatusCode}: {text}", null, response.StatusCode);
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement;
    }

    public static async Task Refused(HttpStatusCode expected, Func<Task> call)
    {
        var e = await Assert.ThrowsAsync<HttpRequestException>(call);
        Assert.True(expected == e.StatusCode, $"Expected {expected}, got {e.Message}");
    }

    public static int Int(this JsonElement e, string name) => e.GetProperty(name).GetInt32();
    public static decimal Money(this JsonElement e, string name) => e.GetProperty(name).GetDecimal();
    public static bool IsNull(this JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null;
}
