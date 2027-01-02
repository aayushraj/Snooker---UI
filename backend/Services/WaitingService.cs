using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <summary>
/// One list for the whole club. Staff invite somebody to a free table, which is then kept for them for a few minutes.
/// The person accepts on their phone, and the staff start the game as always.
/// </summary>
public class WaitingService(
    Db db, WaitingRepository waiting, GuestRepository guests, SessionRepository sessions, TableRepository tables, SettingRepository settings,
    Availability availability, AuditRepository audit, Notifier notifier, TimeProvider time)
{
    private const int MaxWaiting = 50;

    /// <summary>How many on the list come before this person for a table they would take.</summary>
    public static int Ahead(List<WaitingEntry> list, WaitingEntry me) =>
        list.Count(w => w.Status == WaitingStatus.Waiting && w.WaitingId != me.WaitingId && IsBefore(w, me) && (w.TableId is null || me.Wants(w.TableId.Value)));

    private static bool IsBefore(WaitingEntry a, WaitingEntry b) => (a.SortOrder, a.WaitingId).CompareTo((b.SortOrder, b.WaitingId)) < 0;

    /// <summary>Somebody else has the right to this table first.</summary>
    public async Task<bool> OthersFirst(int tableId, WaitingEntry? me) =>
        (await waiting.Active()).Any(w => w.Status == WaitingStatus.Waiting && w.Wants(tableId) && (me is null || (w.WaitingId != me.WaitingId && IsBefore(w, me))));

    public async Task Join(SnookerTable table, int deviceId, string? name, bool anyTable)
    {
        name = Text.Required(name, "Your name", 100);
        var now = time.Now();
        await guests.ExpireOld(now);
        await db.InTransaction(async () =>
        {
            if (await sessions.LatestOfDevice(deviceId, now) is { Status: SessionStatus.Running }) throw AppException.Conflict("You are already playing.");
            if (await guests.LatestOfDevice(deviceId, now.AddHours(-12)) is { Status: RequestStatus.Pending }) throw AppException.Conflict("You have already asked for a table.");
            if (await waiting.ActiveOfDevice(deviceId) is not null) throw AppException.Conflict("You are already on the waiting list.");
            await EnsureRoom();
            await waiting.Add(anyTable ? null : table.TableId, deviceId, name);
        });
        await notifier.Changed();
    }

    public async Task Leave(int deviceId)
    {
        await db.InTransaction(async () =>
        {
            if (await waiting.ActiveOfDevice(deviceId) is not { } mine) return;
            await EndRequest(mine, RequestStatus.Cancelled, null);
            await waiting.SetStatus(mine.WaitingId, WaitingStatus.Left);
        });
        await notifier.Changed();
    }

    /// <summary>Writes down somebody who has no phone at hand.</summary>
    public async Task Add(string? name, int? tableId, CurrentUser me)
    {
        name = Text.Required(name, "Name", 100);
        await db.InTransaction(async () =>
        {
            if (tableId is { } id && await tables.Find(id) is null) throw AppException.NotFound("Table not found.");
            await EnsureRoom();
            var waitingId = await waiting.Add(tableId, null, name, me.UserId);
            await audit.Write("WaitingList", waitingId, AuditAction.Insert, new { name, tableId }, me.UserId);
        });
        await notifier.Changed();
    }

    private async Task EnsureRoom()
    {
        if ((await waiting.Active()).Count >= MaxWaiting) throw AppException.Conflict("The waiting list is full.");
    }

    public Task Invite(int waitingId, int tableId, CurrentUser me) => Change(waitingId, async entry =>
    {
        var table = await tables.Lock(tableId) ?? throw AppException.NotFound("Table not found.");
        if (entry.Status != WaitingStatus.Waiting) throw AppException.Conflict($"{entry.GuestName} is already invited.");
        await availability.EnsureFree(table);
        if (await guests.PendingCount(tableId) > 0) throw AppException.Conflict($"Somebody has asked to play at {table.Label}. Answer that first.");
        await waiting.Invite(waitingId, tableId, time.Now().AddMinutes((double)await settings.GetNumber(SettingRepository.QueueClaim)), null, me.UserId);
        return new { invitedTo = table.Label };
    }, me);

    /// <summary>The table is free for others again, and the person keeps their place.</summary>
    public Task TakeBack(int waitingId, CurrentUser me) => Change(waitingId, async entry =>
    {
        if (entry.Status != WaitingStatus.Invited) throw AppException.Conflict($"{entry.GuestName} is not invited.");
        if (entry.RequestId is not null) throw AppException.Conflict($"{entry.GuestName} has already accepted. Start the game or turn the request down.");
        await waiting.SetStatus(waitingId, WaitingStatus.Waiting, by: me.UserId);
        return new { invitation = "taken back" };
    }, me);

    public Task Remove(int waitingId, CurrentUser me) => Change(waitingId, async entry =>
    {
        await EndRequest(entry, RequestStatus.Rejected, "You were taken off the waiting list.");
        await waiting.SetStatus(waitingId, WaitingStatus.Removed, by: me.UserId);
        return new { removed = entry.GuestName };
    }, me);

    /// <summary>Changes places with the person before or after them.</summary>
    public Task Move(int waitingId, bool up, CurrentUser me) => Change(waitingId, async entry =>
    {
        var list = await waiting.Active();
        var at = list.FindIndex(w => w.WaitingId == waitingId);
        var other = up ? at - 1 : at + 1;
        if (other < 0 || other >= list.Count) throw AppException.Conflict($"{entry.GuestName} is already {(up ? "first" : "last")}.");
        await waiting.SetOrder(waitingId, list[other].SortOrder);
        await waiting.SetOrder(list[other].WaitingId, entry.SortOrder);
        return new { moved = up ? "up" : "down", past = list[other].GuestName };
    }, me);

    private async Task Change(int waitingId, Func<WaitingEntry, Task<object>> change, CurrentUser me)
    {
        await guests.ExpireOld(time.Now());
        await db.InTransaction(async () =>
        {
            var entry = await waiting.Lock(waitingId);
            if (entry is not { Status: WaitingStatus.Waiting or WaitingStatus.Invited }) throw AppException.Conflict("This person is not on the waiting list any more.");
            await audit.Write("WaitingList", waitingId, AuditAction.Update, await change(entry), me.UserId);
        });
        await notifier.Changed();
    }

    private async Task EndRequest(WaitingEntry entry, int status, string? reason)
    {
        if (entry.RequestId is { } id && await guests.Lock(id) is { Status: RequestStatus.Pending }) await guests.Decide(id, status, reason, null);
    }

    public async Task<object> History()
    {
        var labels = (await tables.List()).ToDictionary(t => t.TableId, t => t.Label);
        return (await waiting.Finished(time.Now().AddDays(-1))).Select(w => new
        {
            w.WaitingId, w.GuestName, w.Status, w.CreatedDate, EndedAt = w.ModifiedDate,
            TableLabel = w.InvitedTableId is { } id ? labels.GetValueOrDefault(id) : null,
        });
    }
}
