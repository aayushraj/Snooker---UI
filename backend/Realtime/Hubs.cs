using Microsoft.AspNetCore.SignalR;

namespace SnookerClubApi.Realtime;

/// <summary>
/// Live updates carry no data, only "something changed". Screens then reload from the API, which decides
/// what each person may see. A missed or repeated message therefore does no harm.
/// </summary>
public class StaffHub : Hub;

/// <summary>
/// Customer phones. All of them are told about every change: a game can move to a table other than the one
/// the phone scanned, its bill can be paid much later, and a club only has a handful of phones connected.
/// </summary>
public class TableHub : Hub;

public class Notifier(IHubContext<StaffHub> staff, IHubContext<TableHub> phones, ILogger<Notifier> logger)
{
    /// <summary>Call after the change is saved.</summary>
    public async Task Changed()
    {
        try
        {
            await staff.Clients.All.SendAsync("changed");
            await phones.Clients.All.SendAsync("changed");
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Live update failed"); // the change itself is already saved
        }
    }
}
