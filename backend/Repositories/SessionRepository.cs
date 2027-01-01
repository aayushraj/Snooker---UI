using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

public class SessionRepository(Db db)
{
    public Task<List<TableSession>> Running() => db.Query<TableSession>("SELECT * FROM TableSessions WHERE Status = 1");

    public Task<TableSession?> RunningOnTable(int tableId) =>
        db.First<TableSession>("SELECT * FROM TableSessions WHERE TableId = @tableId AND Status = 1", new { tableId });

    /// <summary>Reads a session and locks it until the transaction ends, so two people cannot change it at once.</summary>
    public Task<TableSession?> Lock(int sessionId) =>
        db.First<TableSession>("SELECT * FROM TableSessions WITH (UPDLOCK) WHERE SessionId = @sessionId AND Status <> 0", new { sessionId });

    /// <summary>The newest session this phone is connected to.</summary>
    public Task<TableSession?> LatestOfDevice(int deviceId, DateTime since) => db.First<TableSession>("""
        SELECT TOP 1 * FROM TableSessions
        WHERE GuestDeviceId = @deviceId AND Status <> 0 AND (Status = 1 OR ISNULL(EndTime, ModifiedDate) > @since)
        ORDER BY CASE WHEN Status = 1 THEN 0 ELSE 1 END, SessionId DESC
        """, new { deviceId, since });

    public Task<int> Start(string code, SnookerTable table, DateTime start, int blockMinutes, string? guestName, int? deviceId, int by) => db.Insert("""
        INSERT INTO TableSessions (SessionCode, TableId, CustomerId, StartTime, RatePerMinute, MinimumType, MinimumMinutes, MinimumAmount,
            ChargeBlockMinutes, GuestName, GuestDeviceId, CreatedBy, ModifiedBy)
        SELECT @code, @TableId, c.CustomerId, @start, @RatePerMinute, @MinimumType, @MinimumMinutes, @MinimumAmount,
            @blockMinutes, @guestName, @deviceId, @by, @by
        FROM Customers c WHERE c.IsAnonymous = 1
        """, new { code, table.TableId, start, table.RatePerMinute, table.MinimumType, table.MinimumMinutes, table.MinimumAmount, blockMinutes, guestName, deviceId, by });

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
