using SnookerClubApi.Infrastructure;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints;

/// <summary>Open to customers. A cookie identifies the phone; nothing here accepts a session or customer id, and an order only from the phone that sent it.</summary>
public static class GuestEndpoints
{
    private const string Cookie = "sc_guest";

    public record PlayInput(string? Name, bool MyReservation);
    public record JoinInput(string? Name, bool AnyTable);
    public record ConnectInput(string? Code);
    public record MemberInput(string? Number);
    public record HelpInput(bool AtMyGame);

    public static void MapGuest(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/guest/{code}").RequireRateLimiting("guest");

        group.MapGet("/", async (string code, HttpContext http, GuestService guests) =>
            await guests.View(code, await guests.Device(http.Request.Cookies[Cookie])));

        group.MapPost("/request", async (string code, PlayInput input, HttpContext http, GuestService guests) =>
            await guests.RequestToPlay(code, await DeviceOrNew(http, guests), input.Name, input.MyReservation));

        group.MapPost("/waiting/join", async (string code, JoinInput input, HttpContext http, GuestService guests, WaitingService queue) =>
            await queue.Join(await guests.Table(code), await DeviceOrNew(http, guests), input.Name, input.AnyTable));
        group.MapPost("/waiting/accept", async (HttpContext http, GuestService guests) => await guests.AcceptInvitation(await KnownDevice(http, guests)));
        group.MapPost("/waiting/leave", async (HttpContext http, GuestService guests, WaitingService queue) => await queue.Leave(await KnownDevice(http, guests)));

        group.MapPost("/cancel-request", async (HttpContext http, GuestService guests) => await guests.CancelRequest(await KnownDevice(http, guests)));
        group.MapPost("/member", async (MemberInput input, HttpContext http, GuestService guests) => await guests.ClaimMember(await KnownDevice(http, guests), input.Number));
        group.MapPost("/request-stop", async (HttpContext http, GuestService guests) => await guests.RequestStop(await KnownDevice(http, guests)));
        group.MapPost("/help", async (string code, HelpInput? input, HttpContext http, GuestService guests) =>
            await guests.AskForHelp(code, await guests.Device(http.Request.Cookies[Cookie]), input?.AtMyGame ?? false));
        group.MapGet("/menu", async (string code, GuestService guests, MenuService menu) =>
        {
            await guests.Table(code); // only for people with a code
            return await menu.ForPhones();
        });
        group.MapPost("/orders", async (string code, PlaceOrder input, HttpContext http, GuestService guests, OrderService orders) =>
            await orders.FromPhone((await guests.Table(code)).TableId, await DeviceOrNew(http, guests), input));
        group.MapPost("/orders/{id:int}/cancel", async (int id, HttpContext http, GuestService guests, OrderService orders) =>
            await orders.CancelFromPhone(id, await KnownDevice(http, guests)));
        group.MapPost("/connect", async (string code, ConnectInput input, HttpContext http, GuestService guests) =>
            await guests.ConnectPhone(code, await DeviceOrNew(http, guests), input.Code));
    }

    private static async Task<int> KnownDevice(HttpContext http, GuestService guests) =>
        await guests.Device(http.Request.Cookies[Cookie]) ?? throw AppException.Forbidden("This phone is not connected to a game.");

    private static async Task<int> DeviceOrNew(HttpContext http, GuestService guests)
    {
        if (await guests.Device(http.Request.Cookies[Cookie]) is { } known) return known;
        var (id, token) = await guests.NewDevice();
        http.Response.Cookies.Append(Cookie, token, new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = http.Request.IsHttps, MaxAge = GuestService.DeviceLifetime,
        });
        return id;
    }
}
