using Microsoft.AspNetCore.Mvc;
using SnookerClubApi.Services;
using System.ComponentModel.DataAnnotations;
using SnookerClubApi.Models;

namespace SnookerClubApi.Endpoints
{
    public static class MapCustomerMembership
    {
        public static void MapCustomerMembershipEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/api/customer-memberships")
                          .WithTags("Customer Memberships");

            group.MapPost("/", ActivateMembership)
                .WithSummary("Activate membership for customer")
                .Produces<CustomerMembership>(201)
                .ProducesProblem(400);

            group.MapDelete("/{customerId}", DeactivateMembership)
                .WithSummary("Deactivate customer's membership")
                .Produces(204)
                .ProducesProblem(404);

            group.MapPost("/{customerId}/sessions", RecordSession)
                .WithSummary("Record a session for membership")
                .Produces<CustomerMembership>(200)
                .ProducesProblem(400);

            group.MapGet("/{customerId}/active", GetActiveMembership)
                .WithSummary("Get active membership")
                .Produces<CustomerMembership>(200)
                .Produces(404);

            // group.MapPost("/{customerId}/upgrade", UpgradeTier)
            //     .WithSummary("Upgrade membership tier")
            //     .Produces<CustomerMembership>(200)
            //     .ProducesProblem(400);
        }

        private static async Task<IResult> ActivateMembership(
            //[FromBody] ActivateMembershipRequest request,
             [FromServices] ICustomerMembershipService service)
        {
            try
            {
                var membership = await service.ActivateMembershipAsync(request.CustomerId, request.PlanId);
                return Results.Created($"/api/customer-memberships/{membership.Id}", membership);
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: 400);
            }
        }

        private static async Task<IResult> DeactivateMembership(
            [FromRoute] int customerId,
            [FromServices] ICustomerMembershipService service)
        {
            var result = await service.DeactivateMembershipAsync(customerId);
            return result ? Results.NoContent() : Results.NotFound();
        }
        private static async Task<IResult> GetActiveMembership(
       [FromRoute] int customerId,
       [FromServices] ICustomerMembershipService service)
        {
            var membership = await service.GetActiveMembershipAsync(customerId);
            return membership is null ? Results.NotFound() : Results.Ok(membership);
        }
        private static async Task<IResult> RecordSession(
            [FromRoute] int customerId,
            [FromServices] ICustomerMembershipService service)
        {
            var membership = await service.RecordSessionAsync(customerId);
            return Results.Ok(membership);
        }
        private static async Task<IResult> UpgradeTier(
            [FromRoute] int customerId,
            [FromServices] ICustomerMembershipService service)
        {
            var membership = await service.UpgdateTierAsync(customerId);
            return Results.Ok(membership);
        }
    }

}