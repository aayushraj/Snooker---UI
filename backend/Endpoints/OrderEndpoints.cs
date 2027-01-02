using SnookerClubApi.Auth;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints;

/// <summary>Food and drinks: the menu, and orders as the staff see them.</summary>
public static class OrderEndpoints
{
    public record StaffOrderInput(int? SessionId, OrderLineInput[]? Items, decimal Total, string? Note, string? Name, Guid? Key);
    public record StatusInput(int Status);
    public record ReasonInput(string? Reason);
    public record CategoryInput(string? CategoryName, int ItemType = 1);
    public record AvailableInput(bool IsAvailable);

    public static void MapOrders(this IEndpointRouteBuilder api)
    {
        var orders = api.MapGroup("/").RequirePermission(Permissions.OrderManage);
        orders.MapGet("/menu", (MenuService m) => m.ForStaff());
        orders.MapPost("/menu/items/{id:int}/available", (int id, AvailableInput input, HttpContext http, MenuService m) =>
            m.SetAvailable(id, input.IsAvailable, http.StaffUser()));
        orders.MapPost("/orders", (StaffOrderInput i, HttpContext http, OrderService o) =>
            o.FromStaff(i.SessionId, new PlaceOrder(i.Items, i.Total, i.Note, i.Name, i.Key), http.StaffUser()));
        orders.MapPost("/orders/{id:int}/status", (int id, StatusInput input, HttpContext http, OrderService o) => o.SetStatus(id, input.Status, http.StaffUser()));
        orders.MapPost("/orders/{id:int}/cancel", (int id, ReasonInput input, HttpContext http, OrderService o) => o.Cancel(id, input.Reason, http.StaffUser()));
        orders.MapPost("/orders/{id:int}/bill", async (int id, HttpContext http, OrderService o) => new { invoiceId = await o.Bill(id, http.StaffUser()) });

        var menu = api.MapGroup("/config/menu").RequirePermission(Permissions.MenuManage);
        menu.MapGet("/", (MenuService m) => m.All());
        menu.MapPost("/categories", (CategoryInput input, HttpContext http, MenuService m) => m.SaveCategory(null, input.CategoryName, input.ItemType, http.StaffUser()));
        menu.MapPut("/categories/{id:int}", (int id, CategoryInput input, HttpContext http, MenuService m) => m.SaveCategory(id, input.CategoryName, input.ItemType, http.StaffUser()));
        menu.MapDelete("/categories/{id:int}", (int id, HttpContext http, MenuService m) => m.DeleteCategory(id, http.StaffUser()));
        menu.MapPost("/items", (SaveItem input, HttpContext http, MenuService m) => m.SaveItem(null, input, http.StaffUser()));
        menu.MapPut("/items/{id:int}", (int id, SaveItem input, HttpContext http, MenuService m) => m.SaveItem(id, input, http.StaffUser()));
        menu.MapDelete("/items/{id:int}", (int id, HttpContext http, MenuService m) => m.DeleteItem(id, http.StaffUser()));
    }
}
