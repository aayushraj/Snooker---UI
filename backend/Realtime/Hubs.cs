using Microsoft.AspNetCore.SignalR;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Realtime;

/// <summary>
/// Live updates carry no data, only "something changed". Screens then reload from the API, which decides
/// what each person may see. A missed or repeated message therefore does no harm.
/// </summary>
public class StaffHub : Hub;

public class TableHub(TableRepository tables) : Hub
{
    /// <summary>A customer phone follows the table whose QR code it scanned.</summary>
    public async Task Follow(string code)
    {
        if (await tables.FindByQr(code) is { } table)
            await Groups.AddToGroupAsync(Context.ConnectionId, Notifier.Group(table.TableId));
    }
}

public class Notifier(IHubContext<StaffHub> staff, IHubContext<TableHub> tables, ILogger<Notifier> logger)
{
    public static string Group(int tableId) => $"table-{tableId}";

    /// <summary>Call after the change is saved.</summary>
    public async Task Changed(params int[] tableIds)
    {
        try
        {
            await staff.Clients.All.SendAsync("changed");
            foreach (var id in tableIds) await tables.Clients.Group(Group(id)).SendAsync("changed");
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Live update failed"); // the change itself is already saved
        }
    }
}
