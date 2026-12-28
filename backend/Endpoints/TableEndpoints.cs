using SnookerClubApi.Models;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints
{
    public static class TableEndpoints
    {
        public static void MapTableEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/api/tables")
                .WithTags("Tables");

            // GET /api/tables
            group.MapGet("/", async (ITableService tableService) =>
            {
                var tables = await tableService.GetAllTablesAsync();
                return Results.Ok(tables);
            })
            .WithName("GetAllTables")
            .WithSummary("Get all tables with their current status and sessions");

            // GET /api/tables/{id}
            group.MapGet("/{id}", async (int id, ITableService tableService) =>
            {
                var table = await tableService.GetTableByIdAsync(id);
                return table is null ? Results.NotFound() : Results.Ok(table);
            })
            .WithName("GetTableById")
            .WithSummary("Get a specific table by ID");

            // POST /api/tables
            group.MapPost("/", async (Table table, ITableService tableService) =>
            {
                var createdTable = await tableService.CreateTableAsync(table);
                return Results.Created($"/api/tables/{createdTable.Id}", createdTable);
            })
            .WithName("CreateTable")
            .WithSummary("Create a new table");

            // PUT /api/tables/{id}
            group.MapPut("/{id}", async (int id, Table table, ITableService tableService) =>
            {
                table.Id = id;
                var updatedTable = await tableService.UpdateTableAsync(table);
                return Results.Ok(updatedTable);
            })
            .WithName("UpdateTable")
            .WithSummary("Update an existing table");

            // DELETE /api/tables/{id}
            group.MapDelete("/{id}", async (int id, ITableService tableService) =>
            {
                var success = await tableService.DeleteTableAsync(id);
                return success ? Results.NoContent() : Results.NotFound();
            })
            .WithName("DeleteTable")
            .WithSummary("Delete a table");

            // POST /api/tables/{id}/start-session
            group.MapPost("/{id}/start-session", async (int id, Session session, ITableService tableService) =>
            {
                var success = await tableService.StartSessionAsync(id, session);
                return success ? Results.Ok(new { message = "Session started successfully" }) : Results.BadRequest(new { message = "Failed to start session" });
            })
            .WithName("StartSession")
            .WithSummary("Start a session on a table");

            // POST /api/tables/{id}/end-session
            group.MapPost("/{id}/end-session", async (int id, ITableService tableService) =>
            {
                var success = await tableService.EndSessionAsync(id);
                return success ? Results.Ok(new { message = "Session ended successfully" }) : Results.BadRequest(new { message = "Failed to end session" });
            })
            .WithName("EndSession")
            .WithSummary("End a session on a table");

            // POST /api/tables/{id}/pause-session
            group.MapPost("/{id}/pause-session", async (int id, ITableService tableService) =>
            {
                var success = await tableService.PauseSessionAsync(id);
                return success ? Results.Ok(new { message = "Session paused successfully" }) : Results.BadRequest(new { message = "Failed to pause session" });
            })
            .WithName("PauseSession")
            .WithSummary("Pause a session on a table");

            // POST /api/tables/{id}/resume-session
            group.MapPost("/{id}/resume-session", async (int id, ITableService tableService) =>
            {
                var success = await tableService.ResumeSessionAsync(id);
                return success ? Results.Ok(new { message = "Session resumed successfully" }) : Results.BadRequest(new { message = "Failed to resume session" });
            })
            .WithName("ResumeSession")
            .WithSummary("Resume a paused session on a table");

            // POST /api/tables/transfer-session
            group.MapPost("/transfer-session", async (TransferSessionRequest request, ITableService tableService) =>
            {
                var success = await tableService.TransferSessionAsync(request.FromTableId, request.ToTableId);
                return success ? Results.Ok(new { message = "Session transferred successfully" }) : Results.BadRequest(new { message = "Failed to transfer session" });
            })
            .WithName("TransferSession")
            .WithSummary("Transfer a session from one table to another");

            // POST /api/tables/{id}/reserve
            group.MapPost("/{id}/reserve", async (int id, Reservation reservation, ITableService tableService) =>
            {
                var success = await tableService.CreateReservationAsync(id, reservation);
                return success ? Results.Ok(new { message = "Table reserved successfully" }) : Results.BadRequest(new { message = "Failed to reserve table" });
            })
            .WithName("ReserveTable")
            .WithSummary("Reserve a table for a future time");

            // POST /api/tables/{id}/cancel-reservation
            group.MapPost("/{id}/cancel-reservation", async (int id, ITableService tableService) =>
            {
                var success = await tableService.CancelReservationAsync(id);
                return success ? Results.Ok(new { message = "Reservation cancelled successfully" }) : Results.BadRequest(new { message = "Failed to cancel reservation" });
            })
            .WithName("CancelReservation")
            .WithSummary("Cancel a table reservation");
        }
    }

    public record TransferSessionRequest(int FromTableId, int ToTableId);
}
