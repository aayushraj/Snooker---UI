using SnookerClubApi.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SnookerClubApi.Repositories
{
    public interface ICustomerRepository
    {
        Task<Customer> GetByIdAsync(int id);
        Task<IEnumerable<Customer>> GetAllAsync();
        Task<Customer> CreateAsync(Customer customer);
        Task<Customer> UpdateAsync(Customer customer);
        Task<bool> DeleteAsync(int id);
        Task<Customer> GetByPhoneAsync(string phone);
        Task<IEnumerable<Customer>> SearchAsync(string query);
    }
}