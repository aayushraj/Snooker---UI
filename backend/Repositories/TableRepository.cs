using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

public class TableRepository(Db db)
{
    private const string Select = """
        SELECT t.*, r.RateName, r.ChargeBy, r.RatePerFrame, r.RatePerMinute, r.MinimumType, r.MinimumMinutes, r.MinimumAmount
        FROM SnookerTables t JOIN TableRates r ON r.TableRateId = t.TableRateId WHERE t.Status <> 0
        """;

    public Task<List<SnookerTable>> List() =>
        db.Query<SnookerTable>($"{Select} ORDER BY LEN(t.TableNumber), t.TableNumber");

    public Task<SnookerTable?> Find(int tableId) =>
        db.First<SnookerTable>($"{Select} AND t.TableId = @tableId", new { tableId });

    /// <summary>Everything that gives a table to somebody locks it first, so it cannot be given away twice.</summary>
    public async Task<SnookerTable?> Lock(int tableId)
    {
        await db.First<int?>("SELECT TableId FROM SnookerTables WITH (UPDLOCK) WHERE TableId = @tableId", new { tableId });
        return await Find(tableId);
    }

    public async Task<bool> IsBooked(int tableId) => await db.First<int>("""
        SELECT (SELECT COUNT(*) FROM TableReservations WHERE TableId = @tableId AND Status = 1)
            + (SELECT COUNT(*) FROM WaitingList WHERE (TableId = @tableId OR InvitedTableId = @tableId) AND Status IN (1, 2))
        """, new { tableId }) > 0;

    public Task<SnookerTable?> FindByQr(string code) =>
        db.First<SnookerTable>($"{Select} AND t.QrCode = @code", new { code });

    public Task<int> Create(string number, string? name, int rateId, int status, string qrCode, int by) => db.Insert("""
        INSERT INTO SnookerTables (TableNumber, TableName, TableRateId, Status, QrCode, CreatedBy, ModifiedBy)
        VALUES (@number, @name, @rateId, @status, @qrCode, @by, @by)
        """, new { number, name, rateId, status, qrCode, by });

    public Task Update(int tableId, string number, string? name, int rateId, int status, int by) => db.Execute("""
        UPDATE SnookerTables SET TableNumber = @number, TableName = @name, TableRateId = @rateId, Status = @status,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE TableId = @tableId AND Status <> 0
        """, new { tableId, number, name, rateId, status, by });

    public Task SetQrCode(int tableId, string qrCode, int by) => db.Execute(
        "UPDATE SnookerTables SET QrCode = @qrCode, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE TableId = @tableId",
        new { tableId, qrCode, by });

    // Rates

    public Task<List<TableRate>> Rates() => db.Query<TableRate>("SELECT * FROM TableRates WHERE Status <> 0 ORDER BY RateName");

    public Task<TableRate?> FindRate(int rateId) =>
        db.First<TableRate>("SELECT * FROM TableRates WHERE TableRateId = @rateId AND Status <> 0", new { rateId });

    public Task<int> CreateRate(TableRate rate, int by) => db.Insert("""
        INSERT INTO TableRates (RateName, ChargeBy, RatePerFrame, RatePerMinute, MinimumType, MinimumMinutes, MinimumAmount, CreatedBy, ModifiedBy)
        VALUES (@RateName, @ChargeBy, @RatePerFrame, @RatePerMinute, @MinimumType, @MinimumMinutes, @MinimumAmount, @by, @by)
        """, new { rate.RateName, rate.ChargeBy, rate.RatePerFrame, rate.RatePerMinute, rate.MinimumType, rate.MinimumMinutes, rate.MinimumAmount, by });

    public Task UpdateRate(TableRate rate, int by) => db.Execute("""
        UPDATE TableRates SET RateName = @RateName, ChargeBy = @ChargeBy, RatePerFrame = @RatePerFrame, RatePerMinute = @RatePerMinute, MinimumType = @MinimumType,
            MinimumMinutes = @MinimumMinutes, MinimumAmount = @MinimumAmount, Status = @Status,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE TableRateId = @TableRateId
        """, new { rate.TableRateId, rate.RateName, rate.ChargeBy, rate.RatePerFrame, rate.RatePerMinute, rate.MinimumType, rate.MinimumMinutes, rate.MinimumAmount, rate.Status, by });

    public async Task<bool> RateInUse(int rateId) =>
        await db.First<int>("SELECT COUNT(*) FROM SnookerTables WHERE TableRateId = @rateId AND Status <> 0", new { rateId }) > 0;
}
