using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting.WindowsServices;
using SnookerClubApi.Auth;
using SnookerClubApi.Endpoints;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;
using SnookerClubApi.Services;

UtcDateTimeHandler.Register();

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    // Windows starts a service in its own system folder.
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null,
});
builder.Services.AddWindowsService(o => o.ServiceName = "SnookerClub");
var services = builder.Services;

services.AddSingleton(TimeProvider.System);
services.AddSingleton<ConnectionFactory>().AddSingleton<DatabaseSetup>().AddSingleton<Notifier>();
services.AddSingleton<Backups>().AddHostedService(s => s.GetRequiredService<Backups>());
services.AddScoped<Db>();
services.AddScoped<UserRepository>().AddScoped<RoleRepository>().AddScoped<SettingRepository>().AddScoped<AuditRepository>()
    .AddScoped<TableRepository>().AddScoped<SessionRepository>().AddScoped<GuestRepository>().AddScoped<InvoiceRepository>()
    .AddScoped<OrderRepository>().AddScoped<MenuRepository>()
    .AddScoped<WaitingRepository>().AddScoped<ReservationRepository>()
    .AddScoped<MemberRepository>().AddScoped<StockRepository>();
services.AddScoped<AccountService>().AddScoped<UserService>().AddScoped<ConfigService>()
    .AddScoped<SessionService>().AddScoped<BillingService>().AddScoped<GuestService>()
    .AddScoped<MenuService>().AddScoped<OrderService>()
    .AddScoped<Availability>().AddScoped<WaitingService>().AddScoped<ReservationService>()
    .AddScoped<MemberService>().AddScoped<StockService>();

services.AddSignalR();
services.AddExceptionHandler<ErrorHandler>();
services.AddAuthentication(StaffAuthentication.Scheme_)
    .AddScheme<AuthenticationSchemeOptions, StaffAuthentication>(StaffAuthentication.Scheme_, null);
services.AddAuthorization();

// The public link runs on this PC and passes on the customer's address and https. Only this PC is trusted to do so.
services.Configure<ForwardedHeadersOptions>(o => o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.OnRejected = async (c, cancel) => await c.HttpContext.Response.WriteAsJsonAsync(new { message = "Too many tries. Please wait a minute." }, cancel);
    AddPerAddress(o, "login", builder.Configuration.GetValue("RateLimits:LoginPerMinute", 20));
    // Everyone on the club Wi-Fi shares one address, so this must allow a full house.
    AddPerAddress(o, "guest", builder.Configuration.GetValue("RateLimits:GuestPerMinute", 1200));
});

var app = builder.Build();

await app.Services.GetRequiredService<DatabaseSetup>().Run();

app.UseForwardedHeaders();
app.UseExceptionHandler(_ => { });
app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "same-origin";
    if (context.Request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";
    return next();
});

ServeFrontend(app);
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api");
api.MapAccount();
api.MapGuest();
api.MapStaff();
api.MapConfig();
api.MapOrders();
api.MapBookings();
api.MapMembers();
app.MapHub<StaffHub>("/hubs/staff").RequirePermission(Permissions.SessionView);
app.MapHub<TableHub>("/hubs/table");

// The address inside each printed QR code.
app.MapGet("/t/{code}", (string code) => Results.Redirect($"/table/?c={Uri.EscapeDataString(code)}"));

app.Run();

static void AddPerAddress(RateLimiterOptions options, string policy, int perMinute) =>
    options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) }));

static void ServeFrontend(WebApplication app)
{
    var path = Path.GetFullPath(app.Configuration["Frontend:Path"] ?? "wwwroot", app.Environment.ContentRootPath);
    if (!Directory.Exists(path))
    {
        app.Logger.LogWarning("No web app at {Path}. Run 'npm run build' in the frontend folder.", path);
        return;
    }
    var files = new PhysicalFileProvider(path);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
}

public partial class Program;
