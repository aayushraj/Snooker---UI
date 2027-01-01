using System.Security.Cryptography;
using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <summary>What the staff can do with tables and sessions.</summary>
public class SessionService(
    Db db, TableRepository tables, SessionRepository sessions, GuestRepository guests, SettingRepository settings,
    BillingService billing, AuditRepository audit, Notifier notifier, TimeProvider time)
{
    private static readonly TimeSpan LinkCodeLifetime = TimeSpan.FromMinutes(5);

    public static Charge ChargeUntil(TableSession s, DateTime end) => ChargeCalculator.Calculate(s.StartTime, end,
        new ChargeTerms(s.RatePerMinute, s.MinimumType, s.MinimumMinutes, s.MinimumAmount, s.ChargeBlockMinutes));

    public async Task<object> Board()
    {
        var now = time.Now();
        await guests.ExpireOld(now);
        var running = (await sessions.Running()).ToDictionary(s => s.TableId);
        var pending = (await guests.Pending()).ToLookup(r => r.TableId);
        var help = (await guests.OpenHelp()).ToDictionary(h => h.TableId);
        return new
        {
            ServerTime = now,
            Tables = (await tables.List()).Select(t =>
            {
                var s = running.GetValueOrDefault(t.TableId);
                return new
                {
                    t.TableId, t.TableNumber, t.Label, t.Status, t.RateName, t.RatePerMinute, t.MinimumType, t.MinimumMinutes, t.MinimumAmount,
                    Session = s is null ? null : new
                    {
                        s.SessionId, s.SessionCode, s.GuestName, s.StartTime, s.StopRequestedAt, s.RatePerMinute,
                        EstimatedCharge = ChargeUntil(s, now).Amount, HasPhone = s.GuestDeviceId is not null,
                    },
                    Requests = pending[t.TableId].Select(r => new { r.RequestId, r.GuestName, r.CreatedDate, r.ExpiresAt }),
                    Help = help.TryGetValue(t.TableId, out var h) ? new { h.HelpRequestId, h.CreatedDate } : null,
                };
            }),
        };
    }

    public async Task<int> Start(int tableId, string? guestName, CurrentUser me)
    {
        var id = await db.InTransaction(() => StartCore(tableId, Text.Optional(guestName, "Name", 100), null, me));
        await notifier.Changed(tableId);
        return id;
    }

    private async Task<int> StartCore(int tableId, string? guestName, int? deviceId, CurrentUser me)
    {
        var table = await tables.Find(tableId) ?? throw AppException.NotFound("Table not found.");
        if (table.Status != TableStatus.InService) throw AppException.Conflict($"{table.Label} is out of service.");
        // The unique index on running sessions is the final guard if two people press Start together.
        if (await sessions.RunningOnTable(tableId) is not null) throw AppException.Conflict($"{table.Label} is already in use.");
        var block = (int)await settings.GetNumber(SettingRepository.ChargeBlock);
        var code = await settings.NextNumber("SESSION");
        var id = await sessions.Start(code, table, time.Now(), block, guestName, deviceId, me.UserId);
        await audit.Write("TableSessions", id, AuditAction.Insert, new { code, table = table.Label, guestName }, me.UserId);
        return id;
    }

    public async Task<int> Approve(int requestId, CurrentUser me)
    {
        var (sessionId, tableId) = await db.InTransaction(async () =>
        {
            var request = await LockPending(requestId);
            if (await sessions.LatestOfDevice(request.GuestDeviceId, time.Now()) is { Status: SessionStatus.Running })
                throw AppException.Conflict("This customer is already playing at another table.");
            var id = await StartCore(request.TableId, request.GuestName, request.GuestDeviceId, me);
            await guests.Decide(requestId, RequestStatus.Approved, null, id, me.UserId);
            await guests.RejectOthers(request.TableId, "The table was given to another customer.", me.UserId);
            return (id, request.TableId);
        });
        await notifier.Changed(tableId);
        return sessionId;
    }

    public async Task Reject(int requestId, string? reason, CurrentUser me)
    {
        var tableId = await db.InTransaction(async () =>
        {
            var request = await LockPending(requestId);
            await guests.Decide(requestId, RequestStatus.Rejected, Text.Optional(reason, "Reason", 300), null, me.UserId);
            return request.TableId;
        });
        await notifier.Changed(tableId);
    }

    private async Task<SessionRequest> LockPending(int requestId)
    {
        var request = await guests.Lock(requestId) ?? throw AppException.NotFound("Request not found.");
        if (request.Status != RequestStatus.Pending || request.ExpiresAt <= time.Now())
            throw AppException.Conflict("This request is no longer waiting.");
        return request;
    }

    /// <param name="atRequestedTime">Charge until the customer asked to stop, instead of until now.</param>
    /// <returns>The id of the bill.</returns>
    public async Task<int> Stop(int sessionId, bool atRequestedTime, CurrentUser me)
    {
        var (invoiceId, tableId) = await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            var table = (await tables.Find(session.TableId))!;
            var now = time.Now();
            if (atRequestedTime && session.StopRequestedAt is null) throw AppException.Conflict("The customer has not asked to stop.");
            var end = atRequestedTime ? session.StopRequestedAt!.Value : now;
            var charge = ChargeUntil(session, end);
            await sessions.Stop(sessionId, end, charge.PlayedMinutes, charge.Amount, me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { stopped = end, confirmed = now, charge.Amount }, me.UserId);
            return (await billing.CreateForSession(session, table.Label, charge, now, me.UserId), session.TableId);
        });
        await notifier.Changed(tableId);
        return invoiceId;
    }

    /// <summary>The customer asked to stop but is still playing.</summary>
    public async Task KeepPlaying(int sessionId, CurrentUser me)
    {
        var tableId = await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            await sessions.SetStopRequested(sessionId, null, me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { stopRequestDismissed = session.StopRequestedAt }, me.UserId);
            return session.TableId;
        });
        await notifier.Changed(tableId);
    }

    public async Task Cancel(int sessionId, string? reason, CurrentUser me)
    {
        reason = Text.Required(reason, "Reason", 300);
        var tableId = await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            await sessions.Cancel(sessionId, time.Now(), reason, me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { cancelled = reason, notCharged = ChargeUntil(session, time.Now()).Amount }, me.UserId);
            return session.TableId;
        });
        await notifier.Changed(tableId);
    }

    /// <summary>Moves a running session. The rate agreed at the start stays.</summary>
    public async Task Transfer(int sessionId, int toTableId, CurrentUser me)
    {
        var fromTableId = await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            var table = await tables.Find(toTableId) ?? throw AppException.NotFound("Table not found.");
            if (table.Status != TableStatus.InService) throw AppException.Conflict($"{table.Label} is out of service.");
            if (await sessions.RunningOnTable(toTableId) is not null) throw AppException.Conflict($"{table.Label} is already in use.");
            await sessions.Move(sessionId, toTableId, me.UserId);
            await guests.RejectOthers(toTableId, "The table was given to another customer.", me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { fromTable = session.TableId, toTable = toTableId }, me.UserId);
            return session.TableId;
        });
        await notifier.Changed(fromTableId, toTableId);
    }

    /// <summary>A short code the customer types to see this session on another phone.</summary>
    public Task<string> NewLinkCode(int sessionId, CurrentUser me) => db.InTransaction(async () =>
    {
        await LockRunning(sessionId);
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        await sessions.SetLinkCode(sessionId, code, time.Now() + LinkCodeLifetime);
        await audit.Write("TableSessions", sessionId, AuditAction.Update, new { linkCode = "created" }, me.UserId);
        return code;
    });

    public async Task HelpDone(int helpRequestId, CurrentUser me)
    {
        if (await guests.CloseHelp(helpRequestId, me.UserId) is { } tableId) await notifier.Changed(tableId);
    }

    private async Task<TableSession> LockRunning(int sessionId)
    {
        var session = await sessions.Lock(sessionId) ?? throw AppException.NotFound("Session not found.");
        return session.Status == SessionStatus.Running ? session : throw AppException.Conflict("This session has already ended.");
    }
}
