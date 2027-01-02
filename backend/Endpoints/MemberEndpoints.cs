using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Repositories;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints;

/// <summary>Customers and their plans, discounts on bills, and stock.</summary>
public static class MemberEndpoints
{
    public record PlanInput(int PlanId);
    public record ReasonInput(string? Reason);
    public record DecideInput(bool Approve, string? Reason);
    public record MemberInput(int? CustomerId);
    public record DiscountInput(int Type, decimal Value, string? Reason);
    public record CountInput(int Counted, string? Notes);
    public record LossInput(int Quantity, string? Reason);

    public static void MapMembers(this IEndpointRouteBuilder api)
    {
        var customers = api.MapGroup("/customers").RequirePermission(Permissions.CustomerManage);
        customers.MapGet("/", (string? q, bool? toCheck, MemberService m) => m.Search(q, toCheck ?? false));
        customers.MapGet("/{id:int}", (int id, HttpContext http, MemberService m) => m.Details(id, http.StaffUser()));
        customers.MapPost("/", (SaveCustomer input, HttpContext http, MemberService m) => m.Save(null, input, http.StaffUser()));
        customers.MapPut("/{id:int}", (int id, SaveCustomer input, HttpContext http, MemberService m) => m.Save(id, input, http.StaffUser()));
        customers.MapPost("/{id:int}/documents", (int id, SaveDocument input, HttpContext http, MemberService m) => m.AddDocument(id, input, http.StaffUser()));
        customers.MapDelete("/{id:int}/documents/{documentId:int}", (int id, int documentId, HttpContext http, MemberService m) => m.DeleteDocument(id, documentId, http.StaffUser()));
        customers.MapPost("/{id:int}/documents/{documentId:int}/files", async (int id, int documentId, HttpContext http, MemberService m) =>
            await m.AddFile(id, documentId, await Body(http.Request), http.StaffUser()));
        customers.MapPost("/{id:int}/submit", (int id, HttpContext http, MemberService m) => m.Submit(id, http.StaffUser()));
        customers.MapPost("/{id:int}/plan", async (int id, PlanInput input, HttpContext http, MemberService m) => new { invoiceId = await m.GivePlan(id, input.PlanId, http.StaffUser()) });
        customers.MapPost("/{id:int}/plan/end", (int id, ReasonInput input, HttpContext http, MemberService m) => m.EndPlan(id, input.Reason, http.StaffUser()));
        customers.MapGet("/plans", (MemberService m) => m.Plans());

        customers.MapPost("/{id:int}/decide", (int id, DecideInput input, HttpContext http, MemberService m) => m.Decide(id, input.Approve, input.Reason, http.StaffUser())).RequirePermission(Permissions.KycVerify);
        customers.MapDelete("/{id:int}", (int id, HttpContext http, MemberService m) => m.Remove(id, http.StaffUser())).RequirePermission(Permissions.KycVerify);
        customers.MapGet("/files/{id:int}", async (int id, MemberService m) =>
        {
            var file = await m.File(id);
            return Results.Bytes(file.Content, file.ContentType);
        }).RequirePermission(Permissions.KycVerify);

        var plans = api.MapGroup("/config/plans").RequirePermission(Permissions.PlanManage);
        plans.MapGet("/", (MemberService m) => m.Plans());
        plans.MapPost("/", (SavePlan input, HttpContext http, MemberService m) => m.SavePlan(null, input, http.StaffUser()));
        plans.MapPut("/{id:int}", (int id, SavePlan input, HttpContext http, MemberService m) => m.SavePlan(id, input, http.StaffUser()));
        plans.MapDelete("/{id:int}", (int id, HttpContext http, MemberService m) => m.DeletePlan(id, http.StaffUser()));

        api.MapPost("/sessions/{id:int}/member", (int id, MemberInput input, HttpContext http, SessionService s) => s.SetMember(id, input.CustomerId, http.StaffUser())).RequirePermission(Permissions.CustomerManage);
        api.MapPost("/invoices/{id:int}/member", (int id, MemberInput input, HttpContext http, BillingService b) => b.SetMember(id, input.CustomerId, http.StaffUser()))
            .RequirePermission(Permissions.BillingPay).RequirePermission(Permissions.CustomerManage);
        api.MapPost("/invoices/{id:int}/discount", (int id, DiscountInput input, HttpContext http, BillingService b) => b.SetDiscount(id, input.Type, input.Value, input.Reason, http.StaffUser()))
            .RequirePermission(Permissions.DiscountGive);

        var stock = api.MapGroup("/stock").RequirePermission(Permissions.StockManage);
        stock.MapGet("/", (StockService s) => s.Overview());
        stock.MapPost("/purchases", (SavePurchase input, HttpContext http, StockService s) => s.Receive(input, http.StaffUser()));
        stock.MapGet("/{id:int}/history", (int id, StockRepository s) => s.History(id));
        stock.MapPost("/{id:int}/count", (int id, CountInput input, HttpContext http, StockService s) => s.Count(id, input.Counted, input.Notes, http.StaffUser()));
        stock.MapPost("/{id:int}/loss", (int id, LossInput input, HttpContext http, StockService s) => s.Loss(id, input.Quantity, input.Reason, http.StaffUser()));
    }

    /// <summary>The file itself is the body of the request. Reading stops as soon as it is too big.</summary>
    private static async Task<byte[]> Body(HttpRequest request)
    {
        using var content = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(buffer)) > 0)
        {
            if (content.Length + read > MemberService.MaxFileBytes) throw AppException.Invalid("This file is too big. At most 3 MB.");
            content.Write(buffer, 0, read);
        }
        return content.ToArray();
    }
}
