using SnookerClubApi.Models;
using System.Threading.Tasks;

namespace SnookerClubApi.Repositories
{
    public interface ICustomerMembershipRepository
    {
        Task<CustomerMembership> CreateAsync(CustomerMembership membership);
        Task<CustomerMembership> UpdateAsync(CustomerMembership membership);
        Task<CustomerMembership?> GetActiveMembershipAsync(int customerId);
        Task<bool> DeactivateMembershipAsync(int membershipId);
        Task<CustomerMembership?> GetByIdAsync(int id);
        Task<CustomerMembership> UpgradeTierAsync(int customerId);
        Task ActivateMembershipAsync(int customerId, int membershipPlanId);
        Task RecordGamePlayedAsync(int customerMembershipId);
        Task UpdateTierAsync(int customerMembershipId, int newTierId);
    }
}