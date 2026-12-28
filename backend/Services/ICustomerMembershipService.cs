using SnookerClubApi.Models;
using System.Threading.Tasks;

namespace SnookerClubApi.Services
{
    public interface ICustomerMembershipService
    {
        Task<CustomerMembership> ActivateMembershipAsync(int customerId, int planId);
        Task<bool> DeactivateMembershipAsync(int customerId);
        Task<CustomerMembership> RecordSessionAsync(int customerId);
        Task<CustomerMembership> GetActiveMembershipAsync(int customerId);
        Task<CustomerMembership> UpgradeTierAsync(int customerId);
        Task UpdateTierAsync(int customerMembershipId, int newTierId);
    }
}