using System.Globalization;
using System.Text.Json;
using SnookerClubApi.Infrastructure;

namespace SnookerClubApi.Repositories;

public record Setting(string SettingKey, string? SettingValue, string DataType, string Category, string? Description);

public class SettingRepository(Db db)
{
    public const string ClubName = "CLUB_NAME", ClubAddress = "CLUB_ADDRESS", ClubPanVat = "CLUB_PAN_VAT", Currency = "CURRENCY",
        TimeZone = "TIME_ZONE", TaxRate = "TAX_RATE", ChargeBlock = "CHARGE_BLOCK_MINUTES", RequestExpiry = "REQUEST_EXPIRY_MINUTES",
        PublicUrl = "PUBLIC_URL", QueueClaim = "QUEUE_CLAIM_MINUTES", ReservationHold = "RESERVATION_HOLD_MINUTES",
        ReservationGrace = "RESERVATION_GRACE_MINUTES", ReservationMaxDays = "RESERVATION_MAX_DAYS";

    public Task<List<Setting>> List() => db.Query<Setting>(
        "SELECT SettingKey, SettingValue, DataType, Category, Description FROM SystemSettings WHERE Status <> 0 ORDER BY SettingId");

    public Task<string?> Get(string key) =>
        db.First<string>("SELECT SettingValue FROM SystemSettings WHERE SettingKey = @key AND Status <> 0", new { key });

    public async Task<decimal> GetNumber(string key) =>
        decimal.Parse(await Get(key) ?? throw new InvalidOperationException($"Setting {key} is missing."), CultureInfo.InvariantCulture);

    public Task Set(string key, string? value, int by) => db.Execute("""
        UPDATE SystemSettings SET SettingValue = @value, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        WHERE SettingKey = @key AND Status <> 0
        """, new { key, value, by });

    /// <summary>Next INV-/SES- number. Call inside a transaction: a rollback also returns the number, so there are no gaps.</summary>
    public async Task<string> NextNumber(string counter) =>
        await db.First<string>("""
            UPDATE DocumentCounters SET LastNumber = LastNumber + 1
            OUTPUT inserted.Prefix + RIGHT('00000' + CAST(inserted.LastNumber AS VARCHAR(10)), CASE WHEN inserted.LastNumber > 99999 THEN 10 ELSE 5 END)
            WHERE CounterKey = @counter
            """, new { counter }) ?? throw new InvalidOperationException($"Counter {counter} is missing.");
}

public class AuditRepository(Db db)
{
    public Task Write(string table, int recordId, AuditAction action, object changes, int userId) => db.Execute("""
        INSERT INTO AuditTrail (TableName, RecordId, Action, ChangesJson, UserId) VALUES (@table, @recordId, @action, @json, @userId)
        """, new { table, recordId, action = (int)action, json = JsonSerializer.Serialize(changes), userId });
}

public enum AuditAction { Insert = 1, Update = 2, Delete = 3 }
