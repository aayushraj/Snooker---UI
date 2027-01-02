using SnookerClubApi.Infrastructure;
using SnookerClubApi.Auth;
using SnookerClubApi.Repositories;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints;

/// <summary>Daily work at the counter: the table board, sessions and bills.</summary>
public static class StaffEndpoints
{
    public record StartInput(string? GuestName);
    public record ReasonInput(string? Reason);
    public record StopInput(bool AtRequestedTime, int? Frames);
    public record TransferInput(int TableId, bool RateChangeConfirmed, int? Frames);
    public record FramesInput(int Frames);
    public record PayInput(int Method, decimal Amount, string? Reference);

    public static void MapStaff(this IEndpointRouteBuilder api)
    {
        api.MapGet("/board", (HttpContext http, SessionService s) => s.Board(http.StaffUser())).RequirePermission(Permissions.SessionView);

        api.MapPost("/tables/{id:int}/start", async (int id, StartInput input, HttpContext http, SessionService s) =>
            new { sessionId = await s.Start(id, input.GuestName, http.StaffUser()) }).RequirePermission(Permissions.SessionStart);
        api.MapPost("/requests/{id:int}/approve", async (int id, HttpContext http, SessionService s) =>
            new { sessionId = await s.Approve(id, http.StaffUser()) }).RequirePermission(Permissions.SessionStart);
        api.MapPost("/requests/{id:int}/reject", (int id, ReasonInput input, HttpContext http, SessionService s) =>
            s.Reject(id, input.Reason, http.StaffUser())).RequirePermission(Permissions.SessionStart);

        api.MapPost("/sessions/{id:int}/stop", async (int id, StopInput input, HttpContext http, SessionService s) =>
            new { invoiceId = await s.Stop(id, input.AtRequestedTime, input.Frames, http.StaffUser()) }).RequirePermission(Permissions.SessionStop);
        api.MapPost("/sessions/{id:int}/frames", (int id, FramesInput input, HttpContext http, SessionService s) =>
            s.SetFrames(id, input.Frames, http.StaffUser())).RequirePermission(Permissions.SessionStop);
        api.MapPost("/sessions/{id:int}/keep-playing", (int id, HttpContext http, SessionService s) =>
            s.KeepPlaying(id, http.StaffUser())).RequirePermission(Permissions.SessionStop);
        api.MapPost("/sessions/{id:int}/cancel", (int id, ReasonInput input, HttpContext http, SessionService s) =>
            s.Cancel(id, input.Reason, http.StaffUser())).RequirePermission(Permissions.SessionCancel);
        api.MapPost("/sessions/{id:int}/transfer", async (int id, TransferInput input, HttpContext http, SessionService s) =>
            new { rateChanged = await s.Transfer(id, input.TableId, input.RateChangeConfirmed, input.Frames, http.StaffUser()) }).RequirePermission(Permissions.SessionTransfer);
        api.MapPost("/sessions/{id:int}/link-code", async (int id, HttpContext http, SessionService s) =>
            new { code = await s.NewLinkCode(id, http.StaffUser()) }).RequirePermission(Permissions.SessionStart);
        api.MapPost("/help/{id:int}/done", (int id, HttpContext http, SessionService s) =>
            s.HelpDone(id, http.StaffUser())).RequirePermission(Permissions.SessionView);

        api.MapGet("/invoices", (bool? open, InvoiceRepository invoices) => invoices.List(open ?? false)).RequirePermission(Permissions.BillingView);
        api.MapGet("/invoices/{id:int}", (int id, BillingService billing) => billing.Details(id, forStaff: true)).RequirePermission(Permissions.BillingView);
        api.MapPost("/invoices/{id:int}/payments", (int id, PayInput input, HttpContext http, BillingService billing) =>
            billing.Pay(id, input.Method, input.Amount, input.Reference, http.StaffUser())).RequirePermission(Permissions.BillingPay);
        api.MapGet("/today", (BillingService billing) => billing.Today()).RequirePermission(Permissions.ReportView);
        api.MapGet("/backup", (Backups backups) => Results.Json(backups.Status())).RequirePermission(Permissions.ReportView);
    }
}
