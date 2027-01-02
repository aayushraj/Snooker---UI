using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <summary>Why nobody else can start at a table. Customers never read whose table it is.</summary>
public record Obstacle(string State, string ForStaff, string ForGuest);

/// <summary>The only place that decides whether a table is free, so every way to start a game follows the same rules.</summary>
public class Availability(SessionRepository sessions, WaitingRepository waiting, ReservationRepository reservations, SettingRepository settings, TimeProvider time)
{
    /// <param name="waitingId">The person on the waiting list who wants to start: a table kept for them is free for them.</param>
    /// <param name="reservationId">The reservation that is being started.</param>
    public async Task<Obstacle?> Find(SnookerTable table, int? waitingId = null, int? reservationId = null)
    {
        if (table.Status != TableStatus.InService)
            return new("outOfService", $"{table.Label} is out of service.", "This table is out of service. Please ask the staff.");
        if (await sessions.RunningOnTable(table.TableId) is not null)
            return new("occupied", $"{table.Label} is already in use.", "This table is being used right now.");
        if (await Due(table.TableId) is { } r && r.ReservationId != reservationId)
            return new("reserved", $"{table.Label} is reserved for {r.GuestName}. Change or cancel the reservation first.", "This table is reserved. Please ask the staff for another one.");
        if (await waiting.InvitedTo(table.TableId) is { } invited && invited.WaitingId != waitingId)
            return new("held", $"{table.Label} is kept for {invited.GuestName} from the waiting list. Take the invitation back first.", "This table is kept for somebody on the waiting list.");
        return null;
    }

    public async Task EnsureFree(SnookerTable table, int? waitingId = null, int? reservationId = null)
    {
        if (await Find(table, waitingId, reservationId) is { } obstacle) throw AppException.Conflict(obstacle.ForStaff);
    }

    /// <summary>The reservation this table is kept free for right now.</summary>
    public async Task<Reservation?> Due(int tableId)
    {
        var (hold, grace) = await Limits();
        return (await reservations.OfTable(tableId)).Find(r => IsDue(r, hold, grace));
    }

    /// <summary>A table is kept free from some time before the start until the customer is too late.</summary>
    public bool IsDue(Reservation r, TimeSpan hold, TimeSpan grace) => r.StartTime - hold <= time.Now() && time.Now() < r.StartTime + grace;

    public async Task<(TimeSpan Hold, TimeSpan Grace)> Limits() => (
        TimeSpan.FromMinutes((double)await settings.GetNumber(SettingRepository.ReservationHold)),
        TimeSpan.FromMinutes((double)await settings.GetNumber(SettingRepository.ReservationGrace)));
}
