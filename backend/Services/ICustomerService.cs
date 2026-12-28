using SnookerClubApi.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SnookerClubApi.Services
{
    public interface ICustomerService
    {
        Task<Customer> CreateCustomerAsync(Customer customer);
        Task<Customer> GetCustomerWithMembershipAsync(int id);
        Task<CustomerMembership> ActivateMembershipAsync(int customerId, int planId);
        Task<bool> DeactivateMembershipAsync(int customerId);
        Task<CustomerMembership> RecordCustomerSessionAsync(int customerId);
        Task<IEnumerable<Customer>> SearchCustomersAsync(string query);
    }
}