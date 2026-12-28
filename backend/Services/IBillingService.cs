using SnookerClubApi.Models;

namespace SnookerClubApi.Services
{
    public interface IBillingService
    {
        Task<IEnumerable<Bill>> GetAllBillsAsync();
        Task<Bill?> GetBillByIdAsync(int id);
        Task<Bill> CreateBillAsync(Bill bill);
        Task<Bill> UpdateBillAsync(Bill bill);
        Task<bool> DeleteBillAsync(int id);
        Task<IEnumerable<Bill>> GetBillsByCustomerIdAsync(int customerId);
        Task<Bill?> GetPendingBillBySessionIdAsync(int sessionId);
        Task<Bill> GenerateBillForSessionAsync(int sessionId, string paymentMethod);
        Task<Bill> PayBillAsync(int billId, string paymentMethod);
        Task<decimal> CalculateSessionAmountAsync(int sessionId);
        Task<decimal> CalculateMembershipDiscountAsync(int customerId, decimal amount);
    }
}
