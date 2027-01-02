using SnookerClubApi.Auth;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints;

/// <summary>The waiting list and reservations, as the staff see them.</summary>
public static class BookingEndpoints
{
    public record WaitingInput(string? GuestName, int? TableId);
    public record InviteInput(int TableId);
    public record MoveInput(bool Up);
    public record ReasonInput(string? Reason);

    public static void MapBookings(this IEndpointRouteBuilder api)
    {
        var queue = api.MapGroup("/waiting").RequirePermission(Permissions.QueueManage);
        queue.MapGet("/history", (WaitingService w) => w.History());
        queue.MapPost("/", (WaitingInput input, HttpContext http, WaitingService w) => w.Add(input.GuestName, input.TableId, http.StaffUser()));
        queue.MapPost("/{id:int}/invite", (int id, InviteInput input, HttpContext http, WaitingService w) => w.Invite(id, input.TableId, http.StaffUser()));
        queue.MapPost("/{id:int}/take-back", (int id, HttpContext http, WaitingService w) => w.TakeBack(id, http.StaffUser()));
        queue.MapPost("/{id:int}/move", (int id, MoveInput input, HttpContext http, WaitingService w) => w.Move(id, input.Up, http.StaffUser()));
        queue.MapPost("/{id:int}/remove", (int id, HttpContext http, WaitingService w) => w.Remove(id, http.StaffUser()));
        queue.MapPost("/{id:int}/start", async (int id, InviteInput input, HttpContext http, SessionService s) =>
            new { sessionId = await s.StartWaiting(id, input.TableId, http.StaffUser()) }).RequirePermission(Permissions.SessionStart);

        var reservations = api.MapGroup("/reservations").RequirePermission(Permissions.ReservationManage);
        reservations.MapGet("/", (ReservationService r) => r.List());
        reservations.MapPost("/", (SaveReservation input, HttpContext http, ReservationService r) => r.Save(null, input, http.StaffUser()));
        reservations.MapPut("/{id:int}", (int id, SaveReservation input, HttpContext http, ReservationService r) => r.Save(id, input, http.StaffUser()));
        reservations.MapPost("/{id:int}/cancel", (int id, ReasonInput input, HttpContext http, ReservationService r) => r.Cancel(id, input.Reason, http.StaffUser()));
        reservations.MapPost("/{id:int}/no-show", (int id, HttpContext http, ReservationService r) => r.NoShow(id, http.StaffUser()));
        reservations.MapPost("/{id:int}/start", async (int id, HttpContext http, SessionService s) =>
            new { sessionId = await s.StartReservation(id, http.StaffUser()) }).RequirePermission(Permissions.SessionStart);
    }
}
