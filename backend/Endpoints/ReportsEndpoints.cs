using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints
{
    public static class ReportsEndpoints
    {
        public static void MapReportsEndpoints(this WebApplication app)
        {
            var group = app.MapGroup("/api/reports")
                .WithTags("Reports");

            // GET /api/reports/revenue/daily/{date}
            group.MapGet("/revenue/daily/{date}", async (DateTime date, IReportsService reportsService) =>
            {
                var report = await reportsService.GetDailyRevenueReportAsync(date);
                return Results.Ok(report);
            })
            .WithName("GetDailyRevenueReport")
            .WithSummary("Get daily revenue report");

            // GET /api/reports/revenue/monthly/{year}/{month}
            group.MapGet("/revenue/monthly/{year}/{month}", async (int year, int month, IReportsService reportsService) =>
            {
                var report = await reportsService.GetMonthlyRevenueReportAsync(year, month);
                return Results.Ok(report);
            })
            .WithName("GetMonthlyRevenueReport")
            .WithSummary("Get monthly revenue report");

            // GET /api/reports/customers
            group.MapGet("/customers", async (DateTime? startDate, DateTime? endDate, IReportsService reportsService) =>
            {
                var report = await reportsService.GetCustomerReportAsync(startDate, endDate);
                return Results.Ok(report);
            })
            .WithName("GetCustomerReport")
            .WithSummary("Get customer report");

            // GET /api/reports/tables/utilization
            group.MapGet("/tables/utilization", async (DateTime? startDate, DateTime? endDate, IReportsService reportsService) =>
            {
                var report = await reportsService.GetTableUtilizationReportAsync(startDate, endDate);
                return Results.Ok(report);
            })
            .WithName("GetTableUtilizationReport")
            .WithSummary("Get table utilization report");

            // GET /api/reports/memberships
            group.MapGet("/memberships", async (IReportsService reportsService) =>
            {
                var report = await reportsService.GetMembershipReportAsync();
                return Results.Ok(report);
            })
            .WithName("GetMembershipReport")
            .WithSummary("Get membership report");

            // GET /api/reports/inventory
            group.MapGet("/inventory", async (IReportsService reportsService) =>
            {
                var report = await reportsService.GetInventoryReportAsync();
                return Results.Ok(report);
            })
            .WithName("GetInventoryReport")
            .WithSummary("Get inventory report");

            // GET /api/reports/procurement
            group.MapGet("/procurement", async (DateTime? startDate, DateTime? endDate, IReportsService reportsService) =>
            {
                var report = await reportsService.GetProcurementReportAsync(startDate, endDate);
                return Results.Ok(report);
            })
            .WithName("GetProcurementReport")
            .WithSummary("Get procurement report");

            // GET /api/reports/customers/top/{top}
            group.MapGet("/customers/top/{top}", async (int top, IReportsService reportsService) =>
            {
                var report = await reportsService.GetTopCustomersReportAsync(top);
                return Results.Ok(report);
            })
            .WithName("GetTopCustomersReport")
            .WithSummary("Get top customers report");

            // GET /api/reports/sessions
            group.MapGet("/sessions", async (DateTime? startDate, DateTime? endDate, IReportsService reportsService) =>
            {
                var report = await reportsService.GetSessionReportAsync(startDate, endDate);
                return Results.Ok(report);
            })
            .WithName("GetSessionReport")
            .WithSummary("Get session report");
        }
    }
}
