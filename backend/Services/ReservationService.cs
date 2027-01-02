using System.Globalization;
using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <param name="CustomerId">The registered customer it is for. Without one it is for a name and a phone number.</param>
/// <param name="Start">Local time in the club, such as 2027-01-31T18:30.</param>
public record SaveReservation(int TableId, string? Start, int Minutes, string? GuestName, string? Mobile, string? Notes, int? CustomerId = null);

/// <summary>Tables reserved by phone. The staff write them down and start the game when the customer arrives.</summary>
public class ReservationService(
    Db db, ReservationRepository reservations, GuestRepository guests, TableRepository tables, MemberRepository members, SettingRepository settings,
    AuditRepository audit, Notifier notifier, TimeProvider time)
{
    public async Task<object> List()
    {
        await guests.ExpireOld(time.Now());
        var labels = (await tables.List()).ToDictionary(t => t.TableId, t => t.Label);
        var list = await reservations.ActiveAndRecent(time.Now().AddDays(-1));
        var known = await members.Members(list.Select(r => r.CustomerId), time.Now());
        return list.Select(r => new
        {
            Member = Discounts.ForScreen(known.GetValueOrDefault(r.CustomerId)),
            r.ReservationId, r.ReservationCode, r.TableId, TableLabel = labels.GetValueOrDefault(r.TableId, "A removed table"),
            r.GuestName, Mobile = r.CallerMobile, r.Notes, r.StartTime, r.EndTime, r.Status, r.CancelReason,
        });
    }

    public async Task<int> Save(int? reservationId, SaveReservation input, CurrentUser me)
    {
        var now = time.Now();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(await settings.Get(SettingRepository.TimeZone) ?? "UTC");
        if (!DateTime.TryParseExact(input.Start, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local) || zone.IsInvalidTime(local))
            throw AppException.Invalid("Enter a valid date and time.");
        if (input.Minutes is < 15 or > 720) throw AppException.Invalid("A reservation can be from 15 minutes to 12 hours.");
        var start = TimeZoneInfo.ConvertTimeToUtc(local, zone);
        var r = new Reservation
        {
            ReservationId = reservationId ?? 0, TableId = input.TableId, StartTime = start, EndTime = start.AddMinutes(input.Minutes),
            GuestName = Text.Required(input.GuestName, "Name", 100), CallerMobile = Mobile(input.Mobile), Notes = Text.Optional(input.Notes, "Note", 200),
        };
        await db.InTransaction(async () =>
        {
            var before = reservationId is { } id ? await LockActive(id) : null;
            if (start != before?.StartTime && start < now.AddMinutes(-1)) throw AppException.Invalid("This time has already passed.");
            if (r.EndTime <= now) throw AppException.Invalid("This time has already passed.");
            var days = (int)await settings.GetNumber(SettingRepository.ReservationMaxDays);
            if (start > now.AddDays(days)) throw AppException.Invalid($"Tables can be reserved up to {days} days ahead.");

            // Locked, so that two people cannot reserve the same time together.
            var table = await tables.Lock(input.TableId) ?? throw AppException.NotFound("Table not found.");
            if ((await reservations.OfTable(table.TableId)).Find(x => x.ReservationId != reservationId && x.StartTime < r.EndTime && r.StartTime < x.EndTime) is { } other)
            {
                string Clock(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, zone).ToString("HH:mm", CultureInfo.InvariantCulture);
                throw AppException.Conflict($"{table.Label} is already reserved for {other.GuestName} from {Clock(other.StartTime)} to {Clock(other.EndTime)}.");
            }
            if (input.CustomerId is { } customer && await members.Find(customer) is null) throw AppException.NotFound("Customer not found.");
            if (before is null)
            {
                r.ReservationCode = await settings.NextNumber("RESERVATION");
                r.ReservationId = await reservations.Create(r, input.CustomerId, me.UserId);
            }
            else await reservations.Update(r, input.CustomerId, me.UserId);
            await audit.Write("TableReservations", r.ReservationId, before is null ? AuditAction.Insert : AuditAction.Update,
                new { table = table.Label, r.StartTime, r.EndTime, r.GuestName, input.CustomerId }, me.UserId);
        });
        await notifier.Changed();
        return r.ReservationId;
    }

    private static string Mobile(string? value)
    {
        var text = Text.Required(value, "Phone number", 20);
        return text.Count(char.IsAsciiDigit) >= 7 && text.All(c => char.IsAsciiDigit(c) || c is ' ' or '+' or '-') ? text : throw AppException.Invalid("Enter a valid phone number.");
    }

    public Task Cancel(int reservationId, string? reason, CurrentUser me) =>
        Close(reservationId, ReservationStatus.Cancelled, Text.Required(reason, "Reason", 300), me);

    public Task NoShow(int reservationId, CurrentUser me) => Close(reservationId, ReservationStatus.NoShow, null, me);

    private async Task Close(int reservationId, int status, string? reason, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var r = await LockActive(reservationId);
            if (status == ReservationStatus.NoShow && time.Now() < r.StartTime) throw AppException.Conflict("The reservation has not started yet. Cancel it instead.");
            await reservations.SetStatus(reservationId, status, reason, me.UserId);
            await audit.Write("TableReservations", reservationId, AuditAction.Update, new { status, reason }, me.UserId);
        });
        await notifier.Changed();
    }

    private async Task<Reservation> LockActive(int id)
    {
        var r = await reservations.Lock(id) ?? throw AppException.NotFound("Reservation not found.");
        return r.Status == ReservationStatus.Reserved ? r : throw AppException.Conflict("This reservation is already closed.");
    }
}
