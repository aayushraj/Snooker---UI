using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

public class WaitingRepository(Db db)
{
    private const int SystemUser = 1;

    /// <summary>Everybody still on the list, the next one first.</summary>
    public Task<List<WaitingEntry>> Active() => db.Query<WaitingEntry>("SELECT * FROM WaitingList WHERE Status IN (1, 2) ORDER BY SortOrder, WaitingId");

    public Task<List<WaitingEntry>> Finished(DateTime since) =>
        db.Query<WaitingEntry>("SELECT TOP 100 * FROM WaitingList WHERE Status > 2 AND ModifiedDate > @since ORDER BY ModifiedDate DESC, WaitingId DESC", new { since });

    public Task<WaitingEntry?> Lock(int waitingId) =>
        db.First<WaitingEntry>("SELECT * FROM WaitingList WITH (UPDLOCK) WHERE WaitingId = @waitingId", new { waitingId });

    public Task<WaitingEntry?> ActiveOfDevice(int deviceId) =>
        db.First<WaitingEntry>("SELECT * FROM WaitingList WHERE GuestDeviceId = @deviceId AND Status IN (1, 2)", new { deviceId });

    public Task<WaitingEntry?> LatestOfDevice(int deviceId, DateTime since) => db.First<WaitingEntry>(
        "SELECT TOP 1 * FROM WaitingList WHERE GuestDeviceId = @deviceId AND CreatedDate > @since ORDER BY WaitingId DESC", new { deviceId, since });

    /// <summary>Whom this table is kept for.</summary>
    public Task<WaitingEntry?> InvitedTo(int tableId) =>
        db.First<WaitingEntry>("SELECT * FROM WaitingList WHERE InvitedTableId = @tableId AND Status = 2", new { tableId });

    public async Task<int> Add(int? tableId, int? deviceId, string name, int by = SystemUser)
    {
        var id = await db.Insert("""
            INSERT INTO WaitingList (TableId, GuestDeviceId, GuestName, CreatedBy, ModifiedBy) VALUES (@tableId, @deviceId, @name, @by, @by)
            """, new { tableId, deviceId, name, by });
        await SetOrder(id, id);
        return id;
    }

    public Task SetOrder(int waitingId, int order) => db.Execute("UPDATE WaitingList SET SortOrder = @order WHERE WaitingId = @waitingId", new { waitingId, order });

    public Task Invite(int waitingId, int tableId, DateTime expiresAt, int? requestId, int by = SystemUser) => db.Execute("""
        UPDATE WaitingList SET Status = 2, InvitedTableId = @tableId, ExpiresAt = @expiresAt, RequestId = @requestId,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE WaitingId = @waitingId
        """, new { waitingId, tableId, expiresAt, requestId, by });

    public Task SetStatus(int waitingId, int status, int? sessionId = null, int by = SystemUser) => db.Execute("""
        UPDATE WaitingList SET Status = @status, InvitedTableId = CASE WHEN @status = 1 THEN NULL ELSE InvitedTableId END, ExpiresAt = NULL,
            RequestId = NULL, SessionId = @sessionId, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE WaitingId = @waitingId
        """, new { waitingId, status, sessionId, by });

    /// <summary>The game was started by mistake, so they get their place back.</summary>
    public Task BackOnList(int sessionId, int by) => db.Execute("""
        UPDATE WaitingList SET Status = 1, InvitedTableId = NULL, SessionId = NULL, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        WHERE SessionId = @sessionId AND Status = 3
        """, new { sessionId, by });
}

public class ReservationRepository(Db db)
{
    public Task<List<Reservation>> Active() => db.Query<Reservation>("SELECT * FROM TableReservations WHERE Status = 1 ORDER BY StartTime, ReservationId");

    public Task<List<Reservation>> ActiveAndRecent(DateTime since) => db.Query<Reservation>(
        "SELECT * FROM TableReservations WHERE Status = 1 OR (Status > 1 AND ModifiedDate > @since) ORDER BY StartTime, ReservationId", new { since });

    /// <summary>The reservations of a table that are not over, the next one first.</summary>
    public Task<List<Reservation>> OfTable(int tableId) =>
        db.Query<Reservation>("SELECT * FROM TableReservations WHERE Status = 1 AND TableId = @tableId ORDER BY StartTime", new { tableId });

    public Task<Reservation?> Lock(int reservationId) =>
        db.First<Reservation>("SELECT * FROM TableReservations WITH (UPDLOCK) WHERE ReservationId = @reservationId AND Status <> 0", new { reservationId });

    public Task<int> Create(Reservation r, int? customerId, int by) => db.Insert("""
        INSERT INTO TableReservations (ReservationCode, CustomerId, TableId, StartTime, EndTime, CallerMobile, GuestName, Notes, CreatedBy, ModifiedBy)
        SELECT @ReservationCode, ISNULL(@customerId, CustomerId), @TableId, @StartTime, @EndTime, @CallerMobile, @GuestName, @Notes, @by, @by FROM Customers WHERE IsAnonymous = 1
        """, new { r.ReservationCode, customerId, r.TableId, r.StartTime, r.EndTime, r.CallerMobile, r.GuestName, r.Notes, by });

    public Task Update(Reservation r, int? customerId, int by) => db.Execute("""
        UPDATE TableReservations SET CustomerId = ISNULL(@customerId, (SELECT CustomerId FROM Customers WHERE IsAnonymous = 1)), TableId = @TableId, StartTime = @StartTime, EndTime = @EndTime, CallerMobile = @CallerMobile, GuestName = @GuestName,
            Notes = @Notes, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE ReservationId = @ReservationId
        """, new { r.ReservationId, customerId, r.TableId, r.StartTime, r.EndTime, r.CallerMobile, r.GuestName, r.Notes, by });

    public Task SetStatus(int reservationId, int status, string? cancelReason, int by) => db.Execute("""
        UPDATE TableReservations SET Status = @status, CancelReason = @cancelReason, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        WHERE ReservationId = @reservationId
        """, new { reservationId, status, cancelReason, by });
}
