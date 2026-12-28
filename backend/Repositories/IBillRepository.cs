using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories
{
    public interface IBillRepository
    {
        Task<IEnumerable<Bill>> GetAllAsync();
        Task<Bill?> GetByIdAsync(int id);
        Task<Bill> CreateAsync(Bill bill);
        Task<Bill> UpdateAsync(Bill bill);
        Task<bool> DeleteAsync(int id);
        Task<IEnumerable<Bill>> GetByCustomerIdAsync(int customerId);
        Task<IEnumerable<Bill>> GetBySessionIdAsync(int sessionId);
        Task<Bill?> GetPendingBillBySessionIdAsync(int sessionId);
    }
}
