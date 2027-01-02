using System.Security.Cryptography;
using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <summary>What the staff can do with tables and sessions.</summary>
public class SessionService(
    Db db, TableRepository tables, SessionRepository sessions, GuestRepository guests, OrderRepository orders, WaitingRepository waiting, ReservationRepository reservations, Availability availability,
    MemberRepository members, SettingRepository settings, BillingService billing, AuditRepository audit, Notifier notifier, TimeProvider time)
{
    private static readonly TimeSpan LinkCodeLifetime = TimeSpan.FromMinutes(5);

    private static ChargeTerms Terms(TableSession s) =>
        new(s.RatePerMinute, s.MinimumType, s.MinimumMinutes, s.MinimumAmount, s.ChargeBlockMinutes, s.ChargeBy, s.RatePerFrame);

    private static Earlier Before(TableSession s) => new(s.Parts.Sum(p => p.PlayedMinutes), s.Parts.Sum(p => p.Amount));

    /// <summary>The whole table charge so far, over every table of the game.</summary>
    public static decimal TotalUntil(TableSession s, DateTime end) =>
        Before(s).Amount + ChargeCalculator.Calculate(s.StartTime, end, Terms(s), Before(s), s.Frames).Amount;

    /// <summary>What staff and the customer see about the price. The parts are there once the rate has changed.</summary>
    public static object[] Parts(TableSession s) =>
        [.. s.Parts.Select(p => new { p.SessionPartId, p.TableLabel, p.ChargeBy, p.RatePerMinute, p.RatePerFrame, p.Frames, p.PlayedMinutes, p.Amount, p.EndTime })];

    public async Task<object> Board(CurrentUser me)
    {
        var now = time.Now();
        await guests.ExpireOld(now);
        var running = (await sessions.Running()).ToDictionary(s => s.TableId);
        var pending = (await guests.Pending()).ToLookup(r => r.TableId);
        var help = (await guests.OpenHelp()).ToDictionary(h => h.TableId);
        var open = await orders.Open();
        var (hold, grace) = await availability.Limits();
        // Close enough to matter to somebody who starts a game now.
        var reserved = (await reservations.Active()).Where(r => r.StartTime < now.AddHours(12)).ToLookup(r => r.TableId);
        var labels = (await tables.List()).ToDictionary(t => t.TableId, t => t.Label);
        var known = await members.Members(running.Values.Select(s => s.CustomerId), now);
        var food = open.Where(o => o.SessionId is not null && o.InvoiceId is null).ToLookup(o => o.SessionId!.Value);
        return new
        {
            ServerTime = now,
            Orders = me.Permissions.Contains(Permissions.OrderManage) ? open.Select(OrderService.ForStaff) : [],
            Waiting = (await waiting.Active()).Select(w => new
            {
                w.WaitingId, w.GuestName, w.CreatedDate, w.TableId, TableLabel = w.TableId is { } only ? labels.GetValueOrDefault(only) : null,
                w.InvitedTableId, InvitedTableLabel = w.InvitedTableId is { } to ? labels.GetValueOrDefault(to) : null,
                w.ExpiresAt, Accepted = w.RequestId is not null, HasPhone = w.GuestDeviceId is not null,
            }),
            Tables = (await tables.List()).Select(t =>
            {
                var s = running.GetValueOrDefault(t.TableId);
                var member = s is null ? null : known.GetValueOrDefault(s.CustomerId);
                var charge = s is null ? 0 : TotalUntil(s, now);
                return new
                {
                    t.TableId, t.TableNumber, t.Label, t.Status, t.RateName, t.TableRateId, t.ChargeBy, t.RatePerFrame, t.RatePerMinute, t.MinimumType, t.MinimumMinutes, t.MinimumAmount,
                    Session = s is null ? null : new
                    {
                        s.SessionId, s.SessionCode, s.GuestName, s.StartTime, s.StopRequestedAt,
                        s.TableRateId, s.ChargeBy, s.RatePerFrame, s.RatePerMinute, s.MinimumType, s.MinimumMinutes, s.MinimumAmount, s.Frames, Parts = Parts(s),
                        Member = Discounts.ForScreen(member), s.MemberClaim, EstimatedDiscount = Discounts.Estimate(member, charge, food[s.SessionId]),
                        EstimatedCharge = charge, OrdersTotal = OrderService.Agreed(food[s.SessionId]), HasPhone = s.GuestDeviceId is not null,
                    },
                    Requests = pending[t.TableId].Select(r => new { r.RequestId, r.GuestName, r.CreatedDate, r.ExpiresAt, r.ReservationId }),
                    Reservation = reserved[t.TableId].Select(r => new
                    {
                        r.ReservationId, r.GuestName, r.StartTime, r.EndTime, IsDue = availability.IsDue(r, hold, grace), IsLate = now >= r.StartTime + grace,
                    }).FirstOrDefault(),
                    Help = help.TryGetValue(t.TableId, out var h) ? new { h.HelpRequestId, h.CreatedDate } : null,
                };
            }),
        };
    }

    public async Task<int> Start(int tableId, string? guestName, CurrentUser me)
    {
        var id = await db.InTransaction(() => StartCore(tableId, Text.Optional(guestName, "Name", 100), me));
        await notifier.Changed();
        return id;
    }

    private async Task<int> StartCore(int tableId, string? guestName, CurrentUser me, int? deviceId = null, WaitingEntry? from = null, int? reservationId = null)
    {
        await guests.ExpireOld(time.Now());
        // The unique index on running sessions is the final guard if two people press Start together.
        var table = await tables.Lock(tableId) ?? throw AppException.NotFound("Table not found.");
        Customer? member = null;
        if (reservationId is { } booked)
        {
            // It may have been cancelled or changed since the customer said it is theirs.
            if (await reservations.Lock(booked) is not { Status: ReservationStatus.Reserved } r || r.TableId != tableId)
                throw AppException.Conflict("This reservation was cancelled or changed. Turn the request down or check the reservation.");
            guestName = r.GuestName;
            if (await members.Find(r.CustomerId, locked: true) is { } known && await members.PlayingAt(known.CustomerId) is null) member = known;
        }
        from ??= deviceId is { } phone ? await waiting.ActiveOfDevice(phone) : null;
        await availability.EnsureFree(table, from?.WaitingId, reservationId);
        var block = (int)await settings.GetNumber(SettingRepository.ChargeBlock);
        var code = await settings.NextNumber("SESSION");
        var id = await sessions.Start(code, table, time.Now(), block, guestName, deviceId, reservationId, me.UserId);
        // What they ordered while waiting goes on the same bill.
        if (deviceId is { } device) await orders.JoinSession(device, id, time.Now() - OrderService.ShowFor, me.UserId);
        if (member is not null) await members.SetOnSession(id, member.CustomerId, member.FullName, me.UserId);
        if (from is not null) await waiting.SetStatus(from.WaitingId, WaitingStatus.Played, id, me.UserId);
        if (reservationId is { } reservation) await reservations.SetStatus(reservation, ReservationStatus.Arrived, null, me.UserId);
        await audit.Write("TableSessions", id, AuditAction.Insert, new { code, table = table.Label, guestName, from?.WaitingId, reservationId }, me.UserId);
        return id;
    }

    /// <summary>Starts for somebody on the waiting list, whether or not they have accepted an invitation.</summary>
    public async Task<int> StartWaiting(int waitingId, int tableId, CurrentUser me)
    {
        await guests.ExpireOld(time.Now());
        var sessionId = await db.InTransaction(async () =>
        {
            var entry = await waiting.Lock(waitingId);
            if (entry is not { Status: WaitingStatus.Waiting or WaitingStatus.Invited }) throw AppException.Conflict("This person is not on the waiting list any more.");
            var id = await StartCore(tableId, entry.GuestName, me, entry.GuestDeviceId, entry);
            if (entry.RequestId is { } request) await guests.Decide(request, RequestStatus.Approved, null, id, me.UserId);
            await guests.RejectOthers(tableId, "The table was given to another customer.", me.UserId);
            return id;
        });
        await notifier.Changed();
        return sessionId;
    }

    /// <summary>The customer has arrived and the staff have checked who they are.</summary>
    public async Task<int> StartReservation(int reservationId, CurrentUser me)
    {
        await guests.ExpireOld(time.Now());
        var sessionId = await db.InTransaction(async () =>
        {
            var r = await reservations.Lock(reservationId) ?? throw AppException.NotFound("Reservation not found.");
            if (r.Status != ReservationStatus.Reserved) throw AppException.Conflict("This reservation is already closed.");
            var id = await StartCore(r.TableId, r.GuestName, me, reservationId: reservationId);
            await guests.RejectOthers(r.TableId, "The table was given to another customer.", me.UserId);
            return id;
        });
        await notifier.Changed();
        return sessionId;
    }

    public async Task<int> Approve(int requestId, CurrentUser me)
    {
        var (sessionId, tableId) = await db.InTransaction(async () =>
        {
            var request = await LockPending(requestId);
            if (await sessions.LatestOfDevice(request.GuestDeviceId, time.Now()) is { Status: SessionStatus.Running })
                throw AppException.Conflict("This customer is already playing at another table.");
            var id = await StartCore(request.TableId, request.GuestName, me, request.GuestDeviceId, reservationId: request.ReservationId);
            await guests.Decide(requestId, RequestStatus.Approved, null, id, me.UserId);
            await guests.RejectOthers(request.TableId, "The table was given to another customer.", me.UserId);
            return (id, request.TableId);
        });
        await notifier.Changed();
        return sessionId;
    }

    public async Task Reject(int requestId, string? reason, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var request = await LockPending(requestId);
            await guests.Decide(requestId, RequestStatus.Rejected, Text.Optional(reason, "Reason", 300), null, me.UserId);
            await guests.ExpireOld(time.Now()); // off the waiting list too
        });
        await notifier.Changed();
    }

    private async Task<SessionRequest> LockPending(int requestId)
    {
        var request = await guests.Lock(requestId) ?? throw AppException.NotFound("Request not found.");
        if (request.Status != RequestStatus.Pending || request.ExpiresAt <= time.Now())
            throw AppException.Conflict("This request is no longer waiting.");
        return request;
    }

    /// <param name="atRequestedTime">Charge until the customer asked to stop, instead of until now.</param>
    /// <param name="frames">For a game charged by frame: how many were finished at this table.</param>
    /// <returns>The id of the bill.</returns>
    public async Task<int> Stop(int sessionId, bool atRequestedTime, int? frames, CurrentUser me)
    {
        var invoiceId = await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            var table = (await tables.Find(session.TableId))!;
            var now = time.Now();
            if (atRequestedTime && session.StopRequestedAt is null) throw AppException.Conflict("The customer has not asked to stop.");
            var end = atRequestedTime ? session.StopRequestedAt!.Value : now;
            var played = Frames(session, frames);
            if (session.ChargeBy == ChargeCalculator.ByFrame && played == 0 && session.Parts.Count == 0) throw AppException.Invalid("Enter how many frames were played.");
            var itsOrders = await orders.LockOfSession(sessionId);
            if (itsOrders.Any(o => o.Status == OrderStatus.New)) throw AppException.Conflict("There is a new order for this table. Accept or cancel it first.");
            var earlier = Before(session);
            var charge = ChargeCalculator.Calculate(session.StartTime, end, Terms(session), earlier, played);
            var total = earlier.Amount + charge.Amount;
            await sessions.SetFrames(sessionId, played, me.UserId);
            await sessions.Stop(sessionId, end, earlier.Minutes + charge.PlayedMinutes, total, me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { stopped = end, confirmed = now, frames = played, Amount = total }, me.UserId);
            return await billing.CreateForSession(session, table.Label, charge, played, itsOrders, now, me.UserId);
        });
        await notifier.Changed();
        return invoiceId;
    }

    /// <param name="customerId">The member who plays, or null: nobody in particular.</param>
    public async Task SetMember(int sessionId, int? customerId, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            var customer = customerId is { } id ? await members.Find(id, locked: true) ?? throw AppException.NotFound("Customer not found.") : null;
            if (customer is not null && customerId != session.CustomerId && await members.PlayingAt(customer.CustomerId) is { } other)
                throw AppException.Conflict($"{customer.FullName} is already playing at {other}.");
            var had = await members.Find(session.CustomerId) is not null;
            await members.SetOnSession(sessionId, customerId, customer?.FullName ?? (had ? null : session.GuestName), me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { customer = customerId }, me.UserId);
        });
        await notifier.Changed();
    }

    private static int Frames(TableSession session, int? frames)
    {
        if (session.ChargeBy != ChargeCalculator.ByFrame) return 0;
        return (frames ?? session.Frames) is var n and >= 0 and <= 500 ? n : throw AppException.Invalid("Enter a valid number of frames.");
    }

    /// <summary>Counts the finished frames of a game that is charged by frame.</summary>
    public async Task SetFrames(int sessionId, int frames, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            if (session.ChargeBy != ChargeCalculator.ByFrame) throw AppException.Conflict("This game is charged by the minute.");
            await sessions.SetFrames(sessionId, Frames(session, frames), me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { framesFrom = session.Frames, framesTo = frames }, me.UserId);
        });
        await notifier.Changed();
    }

    /// <summary>The customer asked to stop but is still playing.</summary>
    public async Task KeepPlaying(int sessionId, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            await sessions.SetStopRequested(sessionId, null, me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { stopRequestDismissed = session.StopRequestedAt }, me.UserId);
        });
        await notifier.Changed();
    }

    public async Task Cancel(int sessionId, string? reason, CurrentUser me)
    {
        reason = Text.Required(reason, "Reason", 300);
        await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            await sessions.Cancel(sessionId, time.Now(), reason, me.UserId);
            await orders.LeaveSession(session, me.UserId); // the table is free of charge, food is not
            await waiting.BackOnList(sessionId, me.UserId);
            if (session.ReservationId is { } reservation) await reservations.SetStatus(reservation, ReservationStatus.Reserved, null, me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { cancelled = reason, notCharged = TotalUntil(session, time.Now()) }, me.UserId);
        });
        await notifier.Changed();
    }

    /// <summary>
    /// Moves a running session. A table with the same rate changes nothing; otherwise the new table's price
    /// counts from now on, and what was played before keeps the old one.
    /// </summary>
    /// <param name="rateChangeConfirmed">The staff saw that the rate is different and said yes.</param>
    /// <param name="frames">For a game charged by frame: how many were finished before the move.</param>
    public async Task<bool> Transfer(int sessionId, int toTableId, bool rateChangeConfirmed, int? frames, CurrentUser me)
    {
        var rateChanged = await db.InTransaction(async () =>
        {
            var session = await LockRunning(sessionId);
            await guests.ExpireOld(time.Now());
            var table = await tables.Lock(toTableId) ?? throw AppException.NotFound("Table not found.");
            await availability.EnsureFree(table);
            var changed = false;
            if (table.TableRateId != session.TableRateId)
            {
                changed = !SamePrice(session, table);
                if (changed)
                {
                    if (!rateChangeConfirmed) throw AppException.Conflict($"The rate at {table.Label} is different. Please confirm the change.");
                    var now = time.Now();
                    var played = Frames(session, frames);
                    var soFar = ChargeCalculator.BeforeMove(session.StartTime, now, Terms(session), Before(session), played);
                    await sessions.ChangeRate(session, soFar, played, now, table, me.UserId);
                }
            }
            await sessions.Move(sessionId, toTableId, me.UserId);
            await guests.MoveHelp(session.TableId, toTableId, me.UserId);
            await guests.RejectOthers(toTableId, "The table was given to another customer.", me.UserId);
            await audit.Write("TableSessions", sessionId, AuditAction.Update, new { fromTable = session.TableId, toTable = toTableId, rateChanged = changed }, me.UserId);
            return changed;
        });
        await notifier.Changed();
        return rateChanged;
    }

    private static bool SamePrice(TableSession s, SnookerTable t) => s.ChargeBy == t.ChargeBy && (t.ChargeBy == ChargeCalculator.ByFrame
        ? s.RatePerFrame == t.RatePerFrame
        : (s.RatePerMinute, s.MinimumType, s.MinimumMinutes, s.MinimumAmount) == (t.RatePerMinute, t.MinimumType, t.MinimumMinutes, t.MinimumAmount));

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
        if (await guests.CloseHelp(helpRequestId, me.UserId) is not null) await notifier.Changed();
    }

    private async Task<TableSession> LockRunning(int sessionId)
    {
        var session = await sessions.Lock(sessionId) ?? throw AppException.NotFound("Session not found.");
        return session.Status == SessionStatus.Running ? session : throw AppException.Conflict("This session has already ended.");
    }
}
