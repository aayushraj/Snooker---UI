using SnookerClubApi.Models;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints
{
    public static class ReservationEndpoints
    {
        public static void MapReservationEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/api/reservations")
                .WithTags("Reservations");

            // GET /api/reservations
            group.MapGet("/", async (IReservationService reservationService) =>
            {
                var reservations = await reservationService.GetAllReservationsAsync();
                return Results.Ok(reservations);
            })
            .WithName("GetAllReservations")
            .WithSummary("Get all reservations");

            // GET /api/reservations/{id}
            group.MapGet("/{id}", async (int id, IReservationService reservationService) =>
            {
                var reservation = await reservationService.GetReservationByIdAsync(id);
                return reservation is null ? Results.NotFound() : Results.Ok(reservation);
            })
            .WithName("GetReservationById")
            .WithSummary("Get a specific reservation by ID");

            // POST /api/reservations
            group.MapPost("/", async (Reservation reservation, IReservationService reservationService) =>
            {
                var createdReservation = await reservationService.CreateReservationAsync(reservation);
                return Results.Created($"/api/reservations/{createdReservation.Id}", createdReservation);
            })
            .WithName("CreateReservation")
            .WithSummary("Create a new reservation");

            // PUT /api/reservations/{id}
            group.MapPut("/{id}", async (int id, Reservation reservation, IReservationService reservationService) =>
            {
                reservation.Id = id;
                var updatedReservation = await reservationService.UpdateReservationAsync(reservation);
                return Results.Ok(updatedReservation);
            })
            .WithName("UpdateReservation")
            .WithSummary("Update an existing reservation");

            // DELETE /api/reservations/{id}
            group.MapDelete("/{id}", async (int id, IReservationService reservationService) =>
            {
                var success = await reservationService.DeleteReservationAsync(id);
                return success ? Results.NoContent() : Results.NotFound();
            })
            .WithName("DeleteReservation")
            .WithSummary("Delete a reservation");
        }
    }
}
