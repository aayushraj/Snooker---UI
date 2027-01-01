using System.Security.Cryptography;
using System.Text;

namespace SnookerClubApi.Infrastructure;

/// <summary>Random tokens. Only the hash is stored, so a copied database cannot be used to log in.</summary>
public static class Tokens
{
    public static string New(int bytes = 32) => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(bytes));
    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

public static class Clock
{
    /// <summary>Current UTC time in whole seconds, matching DATETIME2(0) columns.</summary>
    public static DateTime Now(this TimeProvider time)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
    }
}
