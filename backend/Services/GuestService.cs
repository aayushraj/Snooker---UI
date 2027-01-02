using System.Security.Cryptography;
using System.Text;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <summary>What a customer can see and do from their own phone. Everything is limited to the phone's own session.</summary>
public class GuestService(
    Db db, TableRepository tables, SessionRepository sessions, GuestRepository guests, InvoiceRepository invoices, OrderRepository orders, MenuRepository menu, MemberRepository members,
    WaitingRepository waiting, ReservationRepository reservations, WaitingService queue, Availability availability,
    SettingRepository settings, BillingService billing, Notifier notifier, TimeProvider time)
{
    public static readonly TimeSpan DeviceLifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan ShowFinishedFor = TimeSpan.FromHours(6);
    private const int MaxPendingPerTable = 10, MaxLinkAttempts = 5, SystemUser = 1;

    public async Task<int?> Device(string? token) =>
        string.IsNullOrEmpty(token) ? null : await guests.FindDevice(Tokens.Hash(token), time.Now());

    public async Task<(int Id, string Token)> NewDevice()
    {
        var token = Tokens.New();
        return (await guests.CreateDevice(Tokens.Hash(token), time.Now() + DeviceLifetime), token);
    }

    public async Task<SnookerTable> Table(string code) =>
        await tables.FindByQr(code) ?? throw AppException.NotFound("This QR code is not valid any more. Please ask the staff.");

    public async Task<object> View(string code, int? deviceId)
    {
        var now = time.Now();
        var table = await Table(code);
        await guests.ExpireOld(now);

        object? mySession = null, myRequest = null, myInvoice = null, myWaiting = null;
        WaitingEntry? entry = null;
        List<Order> myOrders = [];
        if (deviceId is { } device)
        {
            var since = now - ShowFinishedFor;
            var session = await sessions.LatestOfDevice(device, since);
            myOrders = await orders.OfDevice(device, since);
            // After the game only what still has to be brought; the rest is on the bill.
            if (session is not null)
                myOrders.AddRange((await orders.OfSession(session.SessionId)).Where(o => session.Status == SessionStatus.Running || o.Status < OrderStatus.Served));
            entry = await waiting.LatestOfDevice(device, now.AddHours(-12));
            if (entry is { Status: WaitingStatus.Waiting or WaitingStatus.Invited or WaitingStatus.Removed or WaitingStatus.Missed })
                myWaiting = new
                {
                    entry.WaitingId, entry.Status, entry.GuestName, entry.ExpiresAt, Ahead = WaitingService.Ahead(await waiting.Active(), entry),
                    TableLabel = await Label(entry.TableId), InvitedTableLabel = await Label(entry.InvitedTableId),
                };
            var request = await guests.LatestOfDevice(device, since);
            // "You missed your turn" is old news once they have asked again or played.
            if (entry is { Status: > WaitingStatus.Invited } && (request?.CreatedDate > entry.ModifiedDate || session?.StartTime > entry.ModifiedDate)) myWaiting = null;
            // A newer request than the last session means the customer wants to play again.
            if (request is not null && (session is null || (session.Status != SessionStatus.Running && request.SessionId != session.SessionId && request.CreatedDate >= session.EndTime)))
                myRequest = new { request.RequestId, request.Status, request.DecisionReason, request.ExpiresAt, request.ReservationId, TableLabel = await Label(request.TableId) };
            else if (session is not null)
            {
                var member = await members.Member(session.CustomerId, now);
                var charge = session.Status == SessionStatus.Running ? SessionService.TotalUntil(session, session.StopRequestedAt ?? now) : (decimal?)null;
                var itsOrders = myOrders.Where(o => o.SessionId == session.SessionId).ToList();
                mySession = new
                {
                    session.SessionId, session.Status, session.StartTime, session.EndTime, session.StopRequestedAt, session.GuestName,
                    session.ChargeBy, session.RatePerFrame, session.Frames, Parts = SessionService.Parts(session),
                    session.RatePerMinute, session.MinimumType, session.MinimumMinutes, session.MinimumAmount, session.ChargeBlockMinutes,
                    EstimatedCharge = charge, EstimatedDiscount = Discounts.Estimate(member, charge ?? 0, itsOrders),
                    Member = Discounts.ForPhone(member), ClaimedMember = session.MemberClaim is not null,
                    OrdersTotal = OrderService.Agreed(itsOrders),
                    TableLabel = await Label(session.TableId), ReservedFrom = session.Status == SessionStatus.Running ? await ReservedFrom(session.TableId, now) : null,
                };
                if (await invoices.IdOfSession(session.SessionId) is { } invoiceId) myInvoice = await billing.Details(invoiceId, forStaff: false);
            }
        }

        return new
        {
            ServerTime = now,
            Club = new { Name = await settings.Get(SettingRepository.ClubName), Currency = await settings.Get(SettingRepository.Currency), TimeZone = await settings.Get(SettingRepository.TimeZone) },
            Table = new
            {
                table.Label, table.ChargeBy, table.RatePerFrame, table.RatePerMinute, table.MinimumType, table.MinimumMinutes, table.MinimumAmount,
                State = (await availability.Find(table, entry?.WaitingId))?.State
                    ?? (entry?.Status != WaitingStatus.Invited && await queue.OthersFirst(table.TableId, entry is { Status: WaitingStatus.Waiting } ? entry : null) ? "waitingList" : "available"),
                ReservedFrom = await ReservedFrom(table.TableId, now),
            },
            WaitingCount = (await waiting.Active()).Count(w => w.Status == WaitingStatus.Waiting), Waiting = myWaiting,
            Request = myRequest, Session = mySession, Invoice = myInvoice,
            Orders = myOrders.OrderByDescending(o => o.OrderId).Select(OrderService.ForGuest), HasMenu = (await menu.Items()).Exists(i => i.ItemType == ItemType.Food),
        };
    }

    private async Task<string?> Label(int? tableId) => tableId is { } id ? (await tables.Find(id))?.Label : null;

    private async Task<DateTime?> ReservedFrom(int tableId, DateTime now) =>
        (await reservations.OfTable(tableId)).Find(r => r.StartTime > now && r.StartTime < now.AddHours(12))?.StartTime;

    /// <param name="myReservation">The customer says the table is reserved for them. The staff check that before they start.</param>
    public async Task RequestToPlay(string code, int deviceId, string? name, bool myReservation) =>
        await Request((await Table(code)).TableId, deviceId, Text.Optional(name, "Name", 100), myReservation);

    /// <summary>Accepts the invitation from the waiting list.</summary>
    public async Task AcceptInvitation(int deviceId)
    {
        await guests.ExpireOld(time.Now());
        if (await waiting.ActiveOfDevice(deviceId) is not { Status: WaitingStatus.Invited, RequestId: null } mine)
            throw AppException.Conflict("The time to accept is over. Please join the list again or see the staff.");
        await Request(mine.InvitedTableId!.Value, deviceId, mine.GuestName, false);
    }

    private async Task Request(int tableId, int deviceId, string? name, bool myReservation)
    {
        var now = time.Now();
        await guests.ExpireOld(now);
        await db.InTransaction(async () =>
        {
            var table = (await tables.Lock(tableId))!;
            var entry = await waiting.ActiveOfDevice(deviceId);
            var reservation = myReservation ? await availability.Due(tableId) ?? throw AppException.Conflict("This table is not reserved right now.") : null;
            if (await availability.Find(table, entry?.WaitingId, reservation?.ReservationId) is { } obstacle) throw AppException.Conflict(obstacle.ForGuest);
            if (await sessions.LatestOfDevice(deviceId, now) is { Status: SessionStatus.Running }) throw AppException.Conflict("You are already playing.");
            if (entry is { Status: WaitingStatus.Invited } && entry.InvitedTableId != tableId) throw AppException.Conflict("Another table is kept for you.");
            if (reservation is null && entry?.Status != WaitingStatus.Invited && await queue.OthersFirst(tableId, entry))
                throw AppException.Conflict("Other people are waiting for a table. Please join the waiting list.");
            if (await guests.PendingCount(tableId) >= MaxPendingPerTable) throw AppException.Conflict("Too many people are asking for this table. Please see the staff.");
            var expires = now.AddMinutes((double)await settings.GetNumber(SettingRepository.RequestExpiry));
            var id = await guests.CreateRequest(tableId, deviceId, name ?? entry?.GuestName, reservation?.ReservationId, expires);
            if (entry is not null && reservation is null) await waiting.Invite(entry.WaitingId, tableId, expires, id);
        });
        await notifier.Changed();
    }

    public async Task CancelRequest(int deviceId)
    {
        var request = await guests.LatestOfDevice(deviceId, time.Now() - ShowFinishedFor);
        if (request is null) return;
        var cancelled = await db.InTransaction(async () =>
        {
            if ((await guests.Lock(request.RequestId))!.Status != RequestStatus.Pending) return false;
            await guests.Decide(request.RequestId, RequestStatus.Cancelled, null, null);
            await guests.ExpireOld(time.Now()); // back to their place on the waiting list
            return true;
        });
        if (!cancelled) throw AppException.Conflict("The staff have already answered this request.");
        await notifier.Changed();
    }

    /// <summary>Says who is playing. The phone is never told whether the number exists: the staff check it.</summary>
    public async Task ClaimMember(int deviceId, string? number)
    {
        number = Text.Required(number, "Your phone or member number", 30);
        await db.InTransaction(async () =>
        {
            var latest = await sessions.LatestOfDevice(deviceId, time.Now());
            if (latest is null || await sessions.Lock(latest.SessionId) is not { Status: SessionStatus.Running } session) throw AppException.Conflict("You are not playing right now.");
            if (await members.Find(session.CustomerId) is not null) throw AppException.Conflict("The staff have already added you.");
            await members.SetClaim(session.SessionId, number);
        });
        await notifier.Changed();
    }

    public async Task RequestStop(int deviceId)
    {
        await db.InTransaction(async () =>
        {
            var mine = await sessions.LatestOfDevice(deviceId, time.Now());
            var session = mine is null ? null : await sessions.Lock(mine.SessionId);
            if (session is not { Status: SessionStatus.Running }) throw AppException.Conflict("You have no game running.");
            // Pressing again must not move the time.
            if (session.StopRequestedAt is null) await sessions.SetStopRequested(session.SessionId, time.Now(), SystemUser);
        });
        await notifier.Changed();
    }

    /// <summary>Staff may have moved the game, so a player's help goes to the table of their game, not the QR code they scanned.</summary>
    /// <param name="atMyGame">The phone is showing its game or the bill of it.</param>
    public async Task AskForHelp(string code, int? deviceId, bool atMyGame)
    {
        var table = await Table(code);
        await db.InTransaction(async () =>
        {
            var latest = deviceId is { } device ? await sessions.LatestOfDevice(device, time.Now() - ShowFinishedFor) : null;
            // Locked so that a move at the same moment cannot leave the help behind.
            var mine = latest is null ? null : await sessions.Lock(latest.SessionId);
            await guests.AskForHelp(mine is not null && (atMyGame || mine.Status == SessionStatus.Running) ? mine.TableId : table.TableId);
        });
        await notifier.Changed();
    }

    /// <summary>Connects this phone to the session at the table, using the code staff gave the customer.</summary>
    public async Task ConnectPhone(string code, int deviceId, string? linkCode)
    {
        var table = await Table(code);
        var connected = await db.InTransaction(async () =>
        {
            var running = await sessions.RunningOnTable(table.TableId);
            var session = running is null ? null : await sessions.Lock(running.SessionId);
            if (session?.LinkCode is null || session.Status != SessionStatus.Running || session.LinkCodeExpiresAt <= time.Now() || session.LinkCodeAttempts >= MaxLinkAttempts)
                return false;
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(session.LinkCode), Encoding.UTF8.GetBytes(linkCode?.Trim() ?? "")))
            {
                await sessions.CountLinkAttempt(session.SessionId);
                return false;
            }
            await sessions.ConnectDevice(session.SessionId, deviceId);
            return true;
        });
        if (!connected) throw AppException.Invalid("That code is wrong or too old. Ask the staff for a new one.");
        await notifier.Changed();
    }
}
