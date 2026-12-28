using SnookerClubApi.Models;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints
{
    public static class BillingEndpoints
    {
        public static void MapBillingEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/api/billing")
                .WithTags("Billing");

            // GET /api/billing
            group.MapGet("/", async (IBillingService billingService) =>
            {
                var bills = await billingService.GetAllBillsAsync();
                return Results.Ok(bills);
            })
            .WithName("GetAllBills")
            .WithSummary("Get all bills");

            // GET /api/billing/{id}
            group.MapGet("/{id}", async (int id, IBillingService billingService) =>
            {
                var bill = await billingService.GetBillByIdAsync(id);
                return bill is null ? Results.NotFound() : Results.Ok(bill);
            })
            .WithName("GetBillById")
            .WithSummary("Get a specific bill by ID");

            // POST /api/billing
            group.MapPost("/", async (Bill bill, IBillingService billingService) =>
            {
                var createdBill = await billingService.CreateBillAsync(bill);
                return Results.Created($"/api/billing/{createdBill.Id}", createdBill);
            })
            .WithName("CreateBill")
            .WithSummary("Create a new bill");

            // PUT /api/billing/{id}
            group.MapPut("/{id}", async (int id, Bill bill, IBillingService billingService) =>
            {
                bill.Id = id;
                var updatedBill = await billingService.UpdateBillAsync(bill);
                return Results.Ok(updatedBill);
            })
            .WithName("UpdateBill")
            .WithSummary("Update an existing bill");

            // DELETE /api/billing/{id}
            group.MapDelete("/{id}", async (int id, IBillingService billingService) =>
            {
                var result = await billingService.DeleteBillAsync(id);
                return result ? Results.Ok() : Results.NotFound();
            })
            .WithName("DeleteBill")
            .WithSummary("Delete a bill");

            // GET /api/billing/customer/{customerId}
            group.MapGet("/customer/{customerId}", async (int customerId, IBillingService billingService) =>
            {
                var bills = await billingService.GetBillsByCustomerIdAsync(customerId);
                return Results.Ok(bills);
            })
            .WithName("GetBillsByCustomerId")
            .WithSummary("Get all bills for a specific customer");

            // POST /api/billing/generate/{sessionId}
            group.MapPost("/generate/{sessionId}", async (int sessionId, GenerateBillRequest request, IBillingService billingService) =>
            {
                try
                {
                    var bill = await billingService.GenerateBillForSessionAsync(sessionId, request.PaymentMethod);
                    return Results.Created($"/api/billing/{bill.Id}", bill);
                }
                catch (InvalidOperationException ex)
                {
                    return Results.BadRequest(ex.Message);
                }
            })
            .WithName("GenerateBillForSession")
            .WithSummary("Generate a bill for a session");

            // POST /api/billing/{id}/pay
            group.MapPost("/{id}/pay", async (int id, PayBillRequest request, IBillingService billingService) =>
            {
                try
                {
                    var bill = await billingService.PayBillAsync(id, request.PaymentMethod);
                    return Results.Ok(bill);
                }
                catch (InvalidOperationException ex)
                {
                    return Results.BadRequest(ex.Message);
                }
            })
            .WithName("PayBill")
            .WithSummary("Pay a bill");

            // GET /api/billing/session/{sessionId}/pending
            group.MapGet("/session/{sessionId}/pending", async (int sessionId, IBillingService billingService) =>
            {
                var bill = await billingService.GetPendingBillBySessionIdAsync(sessionId);
                return bill is null ? Results.NotFound() : Results.Ok(bill);
            })
            .WithName("GetPendingBillBySessionId")
            .WithSummary("Get pending bill for a session");
        }
    }

    public record GenerateBillRequest(string PaymentMethod);
    public record PayBillRequest(string PaymentMethod);
}
