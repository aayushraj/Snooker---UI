using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories
{
    public interface IOrderRepository
    {
        Task<IEnumerable<Order>> GetAllAsync();
        Task<Order?> GetByIdAsync(int id);
        Task<Order> CreateAsync(Order order);
        Task<Order> UpdateAsync(Order order);
        Task<bool> DeleteAsync(int id);
        Task<IEnumerable<Order>> GetByTableIdAsync(int tableId);
    }
}
