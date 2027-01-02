using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

public record HelpRequest(int HelpRequestId, int TableId, DateTime CreatedDate);

/// <summary>Customer phones, their requests to play and their calls for help.</summary>
public class GuestRepository(Db db)
{
    private const int SystemUser = 1;

    public Task<int?> FindDevice(string tokenHash, DateTime now) => db.First<int?>(
        "SELECT GuestDeviceId FROM GuestDevices WHERE TokenHash = @tokenHash AND ExpiresAt > @now", new { tokenHash, now });

    public Task<int> CreateDevice(string tokenHash, DateTime expiresAt) =>
        db.Insert("INSERT INTO GuestDevices (TokenHash, ExpiresAt) VALUES (@tokenHash, @expiresAt)", new { tokenHash, expiresAt });

    /// <summary>Closes everything whose time has run out. Called before anything that depends on it, so no clock has to run in the background.</summary>
    public Task ExpireOld(DateTime now) => db.Execute("""
        UPDATE SessionRequests SET Status = 5, ModifiedDate = SYSUTCDATETIME() WHERE Status = 1 AND ExpiresAt <= @now;
        -- Accepted an invitation, but no game came of it: turned down by the staff, or not answered and then back in their place.
        UPDATE w SET Status = CASE r.Status WHEN 3 THEN 5 ELSE 1 END, InvitedTableId = CASE r.Status WHEN 3 THEN w.InvitedTableId END,
            ExpiresAt = NULL, RequestId = NULL, ModifiedDate = SYSUTCDATETIME()
        FROM WaitingList w JOIN SessionRequests r ON r.RequestId = w.RequestId WHERE w.Status = 2 AND r.Status IN (3, 4, 5);
        -- Did not answer the invitation, or has been on the list since yesterday.
        UPDATE WaitingList SET Status = 6, ExpiresAt = NULL, ModifiedDate = SYSUTCDATETIME()
        WHERE (Status = 2 AND RequestId IS NULL AND ExpiresAt <= @now) OR (Status = 1 AND CreatedDate <= DATEADD(HOUR, -12, @now));
        UPDATE TableReservations SET Status = 4, ModifiedDate = SYSUTCDATETIME() WHERE Status = 1 AND EndTime <= @now;
        """, new { now });

    public Task<List<SessionRequest>> Pending() =>
        db.Query<SessionRequest>("SELECT * FROM SessionRequests WHERE Status = 1 ORDER BY RequestId");

    public Task<int> PendingCount(int tableId) =>
        db.First<int>("SELECT COUNT(*) FROM SessionRequests WHERE Status = 1 AND TableId = @tableId", new { tableId });

    public Task<SessionRequest?> Lock(int requestId) =>
        db.First<SessionRequest>("SELECT * FROM SessionRequests WITH (UPDLOCK) WHERE RequestId = @requestId", new { requestId });

    public Task<SessionRequest?> LatestOfDevice(int deviceId, DateTime since) => db.First<SessionRequest>("""
        SELECT TOP 1 * FROM SessionRequests WHERE GuestDeviceId = @deviceId AND CreatedDate > @since ORDER BY RequestId DESC
        """, new { deviceId, since });

    public Task<int> CreateRequest(int tableId, int deviceId, string? name, int? reservationId, DateTime expiresAt) => db.Insert("""
        INSERT INTO SessionRequests (TableId, GuestDeviceId, GuestName, ReservationId, ExpiresAt, CreatedBy, ModifiedBy)
        VALUES (@tableId, @deviceId, @name, @reservationId, @expiresAt, @SystemUser, @SystemUser)
        """, new { tableId, deviceId, name, reservationId, expiresAt, SystemUser });

    public Task Decide(int requestId, int status, string? reason, int? sessionId, int by = SystemUser) => db.Execute("""
        UPDATE SessionRequests SET Status = @status, DecisionReason = @reason, SessionId = @sessionId,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE RequestId = @requestId
        """, new { requestId, status, reason, sessionId, by });

    public Task RejectOthers(int tableId, string reason, int by) => db.Execute("""
        UPDATE SessionRequests SET Status = 3, DecisionReason = @reason, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        WHERE TableId = @tableId AND Status = 1
        """, new { tableId, reason, by });

    public Task<List<HelpRequest>> OpenHelp() =>
        db.Query<HelpRequest>("SELECT HelpRequestId, TableId, CreatedDate FROM HelpRequests WHERE Status = 1 ORDER BY HelpRequestId");

    public Task AskForHelp(int tableId) => db.Execute("""
        INSERT INTO HelpRequests (TableId, CreatedBy, ModifiedBy)
        SELECT @tableId, @SystemUser, @SystemUser WHERE NOT EXISTS (SELECT 1 FROM HelpRequests WITH (UPDLOCK, HOLDLOCK) WHERE TableId = @tableId AND Status = 1)
        """, new { tableId, SystemUser });

    /// <summary>Takes an open call for help along to another table. If that table already has one, one is enough.</summary>
    public Task MoveHelp(int fromTableId, int toTableId, int by) => db.Execute("""
        UPDATE HelpRequests SET Status = 2, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        WHERE TableId = @fromTableId AND Status = 1
            AND EXISTS (SELECT 1 FROM HelpRequests WITH (UPDLOCK, HOLDLOCK) WHERE TableId = @toTableId AND Status = 1);
        UPDATE HelpRequests SET TableId = @toTableId, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        WHERE TableId = @fromTableId AND Status = 1;
        """, new { fromTableId, toTableId, by });

    public Task<int?> CloseHelp(int helpRequestId, int by) => db.First<int?>("""
        UPDATE HelpRequests SET Status = 2, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        OUTPUT inserted.TableId WHERE HelpRequestId = @helpRequestId AND Status = 1
        """, new { helpRequestId, by });
}
