// In Endpoints/MembershipEndpoints.cs
using Microsoft.AspNetCore.Mvc;
using SnookerClubApi.Models;
using SnookerClubApi.Repositories;
using SnookerClubApi.Services;
using System.ComponentModel.DataAnnotations;

namespace SnookerClubApi.Endpoints
{
    public static class MembershipEndpoints
    {
        public static void MapMembershipEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/api/membership-plans")
                          .WithTags("Membership Plans");

            // Basic CRUD Operations
            group.MapGet("/", GetAllPlans)
                .WithSummary("Get all membership plans")
                .Produces<List<MembershipPlan>>(StatusCodes.Status200OK);

            group.MapGet("/active", GetActivePlans)
                .WithSummary("Get active membership plans")
                .Produces<List<MembershipPlan>>(StatusCodes.Status200OK);

            group.MapGet("/{id}", GetPlanById)
                .WithSummary("Get membership plan details")
                .Produces<MembershipPlan>(StatusCodes.Status200OK)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/", CreatePlan)
                .WithSummary("Create new membership plan")
                .Produces<MembershipPlan>(StatusCodes.Status201Created)
                .ProducesValidationProblem();

            group.MapPut("/{id}", UpdatePlan)
                .WithSummary("Update membership plan")
                .Produces<MembershipPlan>(StatusCodes.Status200OK)
                .Produces(StatusCodes.Status404NotFound)
                .ProducesValidationProblem();

            group.MapDelete("/{id}", DeletePlan)
                .WithSummary("Delete membership plan")
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status404NotFound);

            // Tier Management
            var tierGroup = group.MapGroup("/{planId}/tiers")
                               .WithTags("Membership Tiers");

            tierGroup.MapGet("/", GetPlanTiers)
                .WithSummary("Get all tiers for a plan")
                .Produces<List<MembershipTier>>(StatusCodes.Status200OK)
                .Produces(StatusCodes.Status404NotFound);

            tierGroup.MapPost("/", AddTier)
                .WithSummary("Add new tier to plan")
                .Produces<MembershipTier>(StatusCodes.Status201Created)
                .ProducesValidationProblem();

            tierGroup.MapPut("/{tierId}", UpdateTier)
                .WithSummary("Update membership tier")
                .Produces<MembershipTier>(StatusCodes.Status200OK)
                .Produces(StatusCodes.Status404NotFound)
                .ProducesValidationProblem();

            tierGroup.MapDelete("/{tierId}", RemoveTier)
                .WithSummary("Remove tier from plan")
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status404NotFound);
        }

        #region Plan Operations
        private static async Task<IResult> GetAllPlans(
            [FromServices] IMembershipPlanRepository repository)
        {
            var plans = await repository.GetAllAsync();
            return Results.Ok(plans);
        }

        private static async Task<IResult> GetActivePlans(
            [FromServices] IMembershipPlanRepository repository)
        {
            var plans = await repository.GetActivePlansAsync();
            return Results.Ok(plans);
        }

        private static async Task<IResult> GetPlanById(
            [FromRoute] int id,
            [FromServices] IMembershipPlanRepository repository)
        {
            var plan = await repository.GetByIdAsync(id);
            return plan is null ? Results.NotFound() : Results.Ok(plan);
        }

        private static async Task<IResult> CreatePlan(
            [FromBody] CreateMembershipPlanRequest request,
            [FromServices] IMembershipPlanRepository repository)
        {
            var plan = new MembershipPlan
            {
                Name = request.Name,
                Description = request.Description,
                BaseDiscountPercentage = request.BaseDiscountPercentage,
                BillingPeriod = request.BillingPeriod,
                BillingInterval = request.BillingInterval,
                Fee = request.Fee,
                IsActive = request.IsActive,
                HasTieredBenefits = request.HasTieredBenefits
            };

            var createdPlan = await repository.CreateAsync(plan);
            return Results.Created($"/api/membership-plans/{createdPlan.Id}", createdPlan);
        }

        private static async Task<IResult> UpdatePlan(
            [FromRoute] int id,
            [FromBody] UpdateMembershipPlanRequest request,
            [FromServices] IMembershipPlanRepository repository)
        {
            var existingPlan = await repository.GetByIdAsync(id);
            if (existingPlan is null)
                return Results.NotFound();

            existingPlan.Name = request.Name ?? existingPlan.Name;
            existingPlan.Description = request.Description ?? existingPlan.Description;
            existingPlan.BaseDiscountPercentage = request.BaseDiscountPercentage ?? existingPlan.BaseDiscountPercentage;
            existingPlan.BillingPeriod = request.BillingPeriod ?? existingPlan.BillingPeriod;
            existingPlan.BillingInterval = request.BillingInterval ?? existingPlan.BillingInterval;
            existingPlan.Fee = request.Fee ?? existingPlan.Fee;
            existingPlan.IsActive = request.IsActive ?? existingPlan.IsActive;
            existingPlan.HasTieredBenefits = request.HasTieredBenefits ?? existingPlan.HasTieredBenefits;

            var updatedPlan = await repository.UpdateAsync(existingPlan);
            return Results.Ok(updatedPlan);
        }

        private static async Task<IResult> DeletePlan(
            [FromRoute] int id,
            [FromServices] IMembershipPlanRepository repository)
        {
            var success = await repository.DeleteAsync(id);
            return success ? Results.NoContent() : Results.NotFound();
        }
        #endregion

        #region Tier Operations
        private static async Task<IResult> GetPlanTiers(
            [FromRoute] int planId,
            [FromServices] IMembershipPlanRepository repository)
        {
            var plan = await repository.GetByIdAsync(planId);
            return plan?.Tiers is null ? Results.NotFound() : Results.Ok(plan.Tiers);
        }

        private static async Task<IResult> AddTier(
            [FromRoute] int planId,
            [FromBody] CreateTierRequest request,
            [FromServices] IMembershipPlanRepository repository)
        {
            var tier = new MembershipTier
            {
                MembershipPlanId = planId,
                Name = request.Name,
                GamesRequired = request.GamesRequired,
                AdditionalDiscount = request.AdditionalDiscount,
                GiftDescription = request.GiftDescription
            };

            await repository.AddTierAsync(planId, tier);
            return Results.Created($"/api/membership-plans/{planId}/tiers/{tier.Id}", tier);
        }

        private static async Task<IResult> UpdateTier(
            [FromRoute] int planId,
            [FromRoute] int tierId,
            [FromBody] UpdateTierRequest request,
            [FromServices] IMembershipPlanRepository repository)
        {
            var plan = await repository.GetByIdAsync(planId);
            var tier = plan?.Tiers?.FirstOrDefault(t => t.Id == tierId);
            if (tier is null)
                return Results.NotFound();

            tier.Name = request.Name ?? tier.Name;
            tier.GamesRequired = request.GamesRequired ?? tier.GamesRequired;
            tier.AdditionalDiscount = request.AdditionalDiscount ?? tier.AdditionalDiscount;
            tier.GiftDescription = request.GiftDescription ?? tier.GiftDescription;

            await repository.UpdateTierAsync(tier);
            return Results.Ok(tier);
        }

        private static async Task<IResult> RemoveTier(
            [FromRoute] int planId,
            [FromRoute] int tierId,
            [FromServices] IMembershipPlanRepository repository)
        {
            var plan = await repository.GetByIdAsync(planId);
            if (plan?.Tiers?.Any(t => t.Id == tierId) != true)
                return Results.NotFound();

            await repository.RemoveTierAsync(tierId);
            return Results.NoContent();
        }
        #endregion
    }

    #region Request DTOs
    public class CreateMembershipPlanRequest
    {
        [Required, StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        public string Description { get; set; } = string.Empty;

        [Range(0, 100)]
        public decimal BaseDiscountPercentage { get; set; }

        [Required]
        public BillingPeriod BillingPeriod { get; set; }

        [Range(1, 10)]
        public int BillingInterval { get; set; } = 1;

        [Range(0, double.MaxValue)]
        public decimal Fee { get; set; }

        public bool IsActive { get; set; } = true;
        public bool HasTieredBenefits { get; set; }
    }

    public class UpdateMembershipPlanRequest
    {
        [StringLength(100)]
        public string? Name { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        [Range(0, 100)]
        public decimal? BaseDiscountPercentage { get; set; }

        public BillingPeriod? BillingPeriod { get; set; }

        [Range(1, 10)]
        public int? BillingInterval { get; set; }

                [Range(0, double.MaxValue)]
        public decimal? Fee { get; set; }

        public bool? IsActive { get; set; }
        public bool? HasTieredBenefits { get; set; }
    }

    public class CreateTierRequest
    {
        [Required, StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Range(1, 1000)]
        public int GamesRequired { get; set; }

        [Range(0, 100)]
        public decimal AdditionalDiscount { get; set; }

        [StringLength(500)]
        public string? GiftDescription { get; set; }
    }

    public class UpdateTierRequest
    {
        [StringLength(100)]
        public string? Name { get; set; }

        [Range(1, 1000)]
        public int? GamesRequired { get; set; }

        [Range(0, 100)]
        public decimal? AdditionalDiscount { get; set; }

        [StringLength(500)]
        public string? GiftDescription { get; set; }
    }
    #endregion
}