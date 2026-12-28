using SnookerClubApi.Models;

namespace SnookerClubApi.Services
{
    public interface IReportsService
    {
        Task<object> GetDailyRevenueReportAsync(DateTime date);
        Task<object> GetMonthlyRevenueReportAsync(int year, int month);
        Task<object> GetCustomerReportAsync(DateTime? startDate = null, DateTime? endDate = null);
        Task<object> GetTableUtilizationReportAsync(DateTime? startDate = null, DateTime? endDate = null);
        Task<object> GetMembershipReportAsync();
        Task<object> GetInventoryReportAsync();
        Task<object> GetProcurementReportAsync(DateTime? startDate = null, DateTime? endDate = null);
        Task<object> GetTopCustomersReportAsync(int top = 10);
        Task<object> GetSessionReportAsync(DateTime? startDate = null, DateTime? endDate = null);
    }
}
