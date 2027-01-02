using System.Security.Cryptography;
using System.Text;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <summary>What a customer can see and do from their own phone. Everything is limited to the phone's own session.</summary>
public class GuestService(
    Db db, TableRepository tables, SessionRepository sessions, GuestRepository guests, InvoiceRepository invoices, OrderRepository orders, MenuRepository menu,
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
        var running = await sessions.RunningOnTable(table.TableId);

        object? mySession = null, myRequest = null, myInvoice = null;
        List<Order> myOrders = [];
        if (deviceId is { } device)
        {
            var since = now - ShowFinishedFor;
            var session = await sessions.LatestOfDevice(device, since);
            myOrders = await orders.OfDevice(device, since);
            // After the game only what still has to be brought; the rest is on the bill.
            if (session is not null)
                myOrders.AddRange((await orders.OfSession(session.SessionId)).Where(o => session.Status == SessionStatus.Running || o.Status < OrderStatus.Served));
            var request = await guests.LatestOfDevice(device, since);
            // A newer request than the last session means the customer wants to play again.
            if (request is not null && (session is null || (session.Status != SessionStatus.Running && request.SessionId != session.SessionId && request.CreatedDate >= session.EndTime)))
                myRequest = new { request.RequestId, request.Status, request.DecisionReason, request.ChargeBy, request.ExpiresAt, TableLabel = (await tables.Find(request.TableId))?.Label };
            else if (session is not null)
            {
                mySession = new
                {
                    session.SessionId, session.Status, session.StartTime, session.EndTime, session.StopRequestedAt, session.GuestName,
                    session.ChargeBy, session.RatePerFrame, session.Frames, Parts = SessionService.Parts(session),
                    session.RatePerMinute, session.MinimumType, session.MinimumMinutes, session.MinimumAmount, session.ChargeBlockMinutes,
                    EstimatedCharge = session.Status == SessionStatus.Running ? SessionService.TotalUntil(session, session.StopRequestedAt ?? now) : (decimal?)null,
                    OrdersTotal = OrderService.Agreed(myOrders.Where(o => o.SessionId == session.SessionId)),
                    TableLabel = (await tables.Find(session.TableId))?.Label,
                };
                if (await invoices.IdOfSession(session.SessionId) is { } invoiceId) myInvoice = await billing.Details(invoiceId);
            }
        }

        return new
        {
            ServerTime = now,
            Club = new { Name = await settings.Get(SettingRepository.ClubName), Currency = await settings.Get(SettingRepository.Currency), TimeZone = await settings.Get(SettingRepository.TimeZone) },
            Table = new
            {
                table.Label, table.ChargeBy, table.RatePerFrame, table.RatePerMinute, table.MinimumType, table.MinimumMinutes, table.MinimumAmount,
                State = table.Status != TableStatus.InService ? "outOfService" : running is not null ? "occupied" : "available",
            },
            Request = myRequest, Session = mySession, Invoice = myInvoice,
            Orders = myOrders.OrderByDescending(o => o.OrderId).Select(OrderService.ForGuest), HasMenu = (await menu.Items()).Count > 0,
        };
    }

    public async Task RequestToPlay(string code, int deviceId, string? name, int? chargeBy)
    {
        name = Text.Optional(name, "Name", 100);
        var table = await Table(code);
        var now = time.Now();
        await guests.ExpireOld(now);
        await db.InTransaction(async () =>
        {
            if (table.Status != TableStatus.InService) throw AppException.Conflict("This table is out of service. Please ask the staff.");
            if (await sessions.RunningOnTable(table.TableId) is not null) throw AppException.Conflict("This table is being used right now.");
            if (await sessions.LatestOfDevice(deviceId, now) is { Status: SessionStatus.Running }) throw AppException.Conflict("You are already playing.");
            if (await guests.PendingCount(table.TableId) >= MaxPendingPerTable) throw AppException.Conflict("Too many people are asking for this table. Please see the staff.");
            await guests.CreateRequest(table.TableId, deviceId, name, SessionService.ChooseChargeBy(table, chargeBy), now.AddMinutes((double)await settings.GetNumber(SettingRepository.RequestExpiry)));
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
            return true;
        });
        if (!cancelled) throw AppException.Conflict("The staff have already answered this request.");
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
