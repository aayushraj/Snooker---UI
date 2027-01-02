namespace SnookerClubApi.Auth;

/// <summary>Codes in the Permissions table. Add new ones with a numbered database script.</summary>
public static class Permissions
{
    public const string SessionView = "SESSION.VIEW";
    public const string SessionStart = "SESSION.START";
    public const string SessionStop = "SESSION.STOP";
    public const string SessionCancel = "SESSION.CANCEL";
    public const string SessionTransfer = "SESSION.TRANSFER";
    public const string BillingView = "BILLING.VIEW";
    public const string BillingPay = "BILLING.PAY";
    public const string OrderManage = "ORDER.MANAGE";
    public const string MenuManage = "MENU.MANAGE";
    public const string QueueManage = "QUEUE.MANAGE";
    public const string ReservationManage = "RESERVATION.MANAGE";
    public const string CustomerManage = "CUSTOMER.MANAGE";
    public const string KycVerify = "KYC.VERIFY";
    public const string PlanManage = "PLAN.MANAGE";
    public const string DiscountGive = "DISCOUNT.GIVE";
    public const string StockManage = "STOCK.MANAGE";
    public const string ReportView = "REPORT.VIEW";
    public const string TableManage = "TABLE.MANAGE";
    public const string SettingsManage = "SETTINGS.MANAGE";
    public const string UserManage = "USER.MANAGE";
    public const string RoleManage = "ROLE.MANAGE";

    public const string ClaimType = "perm";
    /// <summary>Roles at this level or above (1 and 2) always have every permission.</summary>
    public const int FullAccessLevel = 2;

    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(p => p.RequireClaim(ClaimType, permission));
}
