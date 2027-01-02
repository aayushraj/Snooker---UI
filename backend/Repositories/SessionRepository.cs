using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Services;

namespace SnookerClubApi.Repositories;

public class SessionRepository(Db db)
{
    public async Task<List<TableSession>> Running()
    {
        var running = await db.Query<TableSession>("SELECT * FROM TableSessions WHERE Status = 1");
        var parts = (await db.Query<SessionPart>($"{SelectParts} JOIN TableSessions s ON s.SessionId = p.SessionId AND s.Status = 1 ORDER BY p.SessionPartId")).ToLookup(p => p.SessionId);
        foreach (var s in running) s.Parts = [.. parts[s.SessionId]];
        return running;
    }

    private const string SelectParts = """
        SELECT p.*, ISNULL(NULLIF(t.TableName, ''), 'Table ' + t.TableNumber) AS TableLabel
        FROM SessionParts p JOIN SnookerTables t ON t.TableId = p.TableId
        """;

    private async Task<TableSession?> WithParts(Task<TableSession?> find)
    {
        var s = await find;
        if (s is not null) s.Parts = await db.Query<SessionPart>($"{SelectParts} WHERE p.SessionId = @SessionId ORDER BY p.SessionPartId", new { s.SessionId });
        return s;
    }

    public Task<TableSession?> RunningOnTable(int tableId) =>
        db.First<TableSession>("SELECT * FROM TableSessions WHERE TableId = @tableId AND Status = 1", new { tableId });

    /// <summary>Reads a session and locks it until the transaction ends, so two people cannot change it at once.</summary>
    public Task<TableSession?> Lock(int sessionId) => WithParts(
        db.First<TableSession>("SELECT * FROM TableSessions WITH (UPDLOCK) WHERE SessionId = @sessionId AND Status <> 0", new { sessionId }));

    /// <summary>The newest session this phone is connected to.</summary>
    public Task<TableSession?> LatestOfDevice(int deviceId, DateTime since) => WithParts(db.First<TableSession>("""
        SELECT TOP 1 * FROM TableSessions
        WHERE GuestDeviceId = @deviceId AND Status <> 0 AND (Status = 1 OR ISNULL(EndTime, ModifiedDate) > @since)
        ORDER BY CASE WHEN Status = 1 THEN 0 ELSE 1 END, SessionId DESC
        """, new { deviceId, since }));

    public Task<int> Start(string code, SnookerTable table, DateTime start, int blockMinutes, string? guestName, int? deviceId, int? reservationId, int by) => db.Insert("""
        INSERT INTO TableSessions (SessionCode, TableId, CustomerId, StartTime, TableRateId, ChargeBy, RatePerFrame, RatePerMinute, MinimumType, MinimumMinutes, MinimumAmount,
            ChargeBlockMinutes, GuestName, GuestDeviceId, ReservationId, CreatedBy, ModifiedBy)
        SELECT @code, @TableId, c.CustomerId, @start, @TableRateId, @ChargeBy, @RatePerFrame, @RatePerMinute, @MinimumType, @MinimumMinutes, @MinimumAmount,
            @blockMinutes, @guestName, @deviceId, @reservationId, @by, @by
        FROM Customers c WHERE c.IsAnonymous = 1
        """, new { code, table.TableId, start, table.TableRateId, table.ChargeBy, table.RatePerFrame, table.RatePerMinute, table.MinimumType, table.MinimumMinutes, table.MinimumAmount, blockMinutes, guestName, deviceId, reservationId, by });

    public Task Stop(int sessionId, DateTime end, int playedMinutes, decimal charge, int by) => db.Execute("""
        UPDATE TableSessions SET Status = 2, EndTime = @end, PlayedMinutes = @playedMinutes, TableCharge = @charge, LinkCode = NULL,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE SessionId = @sessionId
        """, new { sessionId, end, playedMinutes, charge, by });

    public Task Cancel(int sessionId, DateTime end, string reason, int by) => db.Execute("""
        UPDATE TableSessions SET Status = 4, EndTime = @end, CancelReason = @reason, LinkCode = NULL,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE SessionId = @sessionId
        """, new { sessionId, end, reason, by });

    public Task Move(int sessionId, int tableId, int by) => db.Execute(
        "UPDATE TableSessions SET TableId = @tableId, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE SessionId = @sessionId",
        new { sessionId, tableId, by });

    /// <summary>Closes what was played so far and continues at the price of the new table.</summary>
    public async Task ChangeRate(TableSession s, Charge soFar, int frames, DateTime at, SnookerTable table, int by)
    {
        await db.Execute("""
            INSERT INTO SessionParts (SessionId, TableId, ChargeBy, RatePerMinute, RatePerFrame, Frames, PlayedMinutes, Amount, EndTime, CreatedBy, ModifiedBy)
            VALUES (@SessionId, @TableId, @ChargeBy, @RatePerMinute, @RatePerFrame, @frames, @PlayedMinutes, @Amount, @at, @by, @by)
            """, new { s.SessionId, s.TableId, s.ChargeBy, s.RatePerMinute, s.RatePerFrame, frames, soFar.PlayedMinutes, soFar.Amount, at, by });
        await db.Execute("""
            UPDATE TableSessions SET TableRateId = @TableRateId, ChargeBy = @ChargeBy, RatePerFrame = @RatePerFrame, RatePerMinute = @RatePerMinute,
                MinimumType = @MinimumType, MinimumMinutes = @MinimumMinutes, MinimumAmount = @MinimumAmount, Frames = 0, StopRequestedAt = NULL
            WHERE SessionId = @SessionId
            """, new { s.SessionId, table.TableRateId, table.ChargeBy, table.RatePerFrame, table.RatePerMinute, table.MinimumType, table.MinimumMinutes, table.MinimumAmount });
    }

    public Task SetFrames(int sessionId, int frames, int by) => db.Execute(
        "UPDATE TableSessions SET Frames = @frames, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE SessionId = @sessionId",
        new { sessionId, frames, by });

    public Task SetStopRequested(int sessionId, DateTime? at, int by) => db.Execute(
        "UPDATE TableSessions SET StopRequestedAt = @at, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE SessionId = @sessionId",
        new { sessionId, at, by });

    public Task SetLinkCode(int sessionId, string code, DateTime expiresAt) => db.Execute(
        "UPDATE TableSessions SET LinkCode = @code, LinkCodeExpiresAt = @expiresAt, LinkCodeAttempts = 0 WHERE SessionId = @sessionId",
        new { sessionId, code, expiresAt });

    public Task CountLinkAttempt(int sessionId) =>
        db.Execute("UPDATE TableSessions SET LinkCodeAttempts = LinkCodeAttempts + 1 WHERE SessionId = @sessionId", new { sessionId });

    public Task ConnectDevice(int sessionId, int deviceId) =>
        db.Execute("UPDATE TableSessions SET GuestDeviceId = @deviceId, LinkCode = NULL WHERE SessionId = @sessionId", new { sessionId, deviceId });
}
