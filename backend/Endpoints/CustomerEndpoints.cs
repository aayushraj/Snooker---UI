using Microsoft.AspNetCore.Mvc;
using SnookerClubApi.Services;
using System.ComponentModel.DataAnnotations;
using SnookerClubApi.Models;


namespace SnookerClubApi.Endpoints
{
    public static class CustomerEndpoints
    {
        public static void MapCustomerEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/api/customers")
                          .WithTags("Customers");

            // Basic CRUD
            group.MapPost("/", CreateCustomer)
                .WithSummary("Create a new customer")
                .Produces<Customer>(StatusCodes.Status201Created)
                .ProducesValidationProblem();

            group.MapGet("/{id}", GetCustomer)
                .WithSummary("Get customer with membership info")
                .Produces<Customer>(StatusCodes.Status200OK)
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/", SearchCustomers)
                .WithSummary("Search customers by name or phone")
                .Produces<List<Customer>>(StatusCodes.Status200OK);

        }

        private static async Task<IResult> CreateCustomer(
            [FromBody] CreateCustomerRequest request,
            [FromServices] ICustomerService service)
        {
            try
            {
                var customer = new Customer
                {
                    Name = request.Name,
                    Phone = request.Phone,
                    Email = request.Email
                };

                var createdCustomer = await service.CreateCustomerAsync(customer);
                return Results.Created($"/api/customers/{createdCustomer.Id}", createdCustomer);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        }

        private static async Task<IResult> GetCustomer(
            [FromRoute] int id,
            [FromServices] ICustomerService service)
        {
            var customer = await service.GetCustomerWithMembershipAsync(id);
            return customer is null ? Results.NotFound() : Results.Ok(customer);
        }

        private static async Task<IResult> SearchCustomers(
            [FromQuery] string query,
            [FromServices] ICustomerService service)
        {
            var customers = await service.SearchCustomersAsync(query ?? string.Empty);
            return Results.Ok(customers);
        }


        // Request DTOs
        public class CreateCustomerRequest
        {
            [Required, StringLength(100)]
            public string Name { get; set; } = string.Empty;

            [Required, StringLength(20)]
            public string Phone { get; set; } = string.Empty;

            [EmailAddress, StringLength(100)]
            public string? Email { get; set; }
        }
    }
}
