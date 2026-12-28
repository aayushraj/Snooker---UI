using SnookerClubApi.Models;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints
{
    public static class OrderEndpoints
    {
        public static void MapOrderEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/api/orders")
                .WithTags("Orders");

            // GET /api/orders
            group.MapGet("/", async (IOrderService orderService) =>
            {
                var orders = await orderService.GetAllOrdersAsync();
                return Results.Ok(orders);
            })
            .WithName("GetAllOrders")
            .WithSummary("Get all orders");

            // GET /api/orders/{id}
            group.MapGet("/{id}", async (int id, IOrderService orderService) =>
            {
                var order = await orderService.GetOrderByIdAsync(id);
                return order is null ? Results.NotFound() : Results.Ok(order);
            })
            .WithName("GetOrderById")
            .WithSummary("Get a specific order by ID");

            // POST /api/orders
            group.MapPost("/", async (Order order, IOrderService orderService) =>
            {
                var createdOrder = await orderService.CreateOrderAsync(order);
                return Results.Created($"/api/orders/{createdOrder.Id}", createdOrder);
            })
            .WithName("CreateOrder")
            .WithSummary("Create a new order");

            // PUT /api/orders/{id}
            group.MapPut("/{id}", async (int id, Order order, IOrderService orderService) =>
            {
                order.Id = id;
                var updatedOrder = await orderService.UpdateOrderAsync(order);
                return Results.Ok(updatedOrder);
            })
            .WithName("UpdateOrder")
            .WithSummary("Update an existing order");

            // DELETE /api/orders/{id}
            group.MapDelete("/{id}", async (int id, IOrderService orderService) =>
            {
                var success = await orderService.DeleteOrderAsync(id);
                return success ? Results.NoContent() : Results.NotFound();
            })
            .WithName("DeleteOrder")
            .WithSummary("Delete an order");

            // GET /api/orders/table/{tableId}
            group.MapGet("/table/{tableId}", async (int tableId, IOrderService orderService) =>
            {
                var orders = await orderService.GetOrdersByTableIdAsync(tableId);
                return Results.Ok(orders);
            })
            .WithName("GetOrdersByTableId")
            .WithSummary("Get all orders for a specific table");
        }
    }
}
