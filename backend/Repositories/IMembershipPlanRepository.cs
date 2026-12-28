// In Repositories/IMembershipPlanRepository.cs
using SnookerClubApi.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SnookerClubApi.Repositories
{
    public interface IMembershipPlanRepository
    {
        Task<IEnumerable<MembershipPlan>> GetAllAsync();
        Task<IEnumerable<MembershipPlan>> GetActivePlansAsync();
        Task<MembershipPlan?> GetByIdAsync(int id);
        Task<MembershipPlan> CreateAsync(MembershipPlan membershipPlan);
        Task<MembershipPlan> UpdateAsync(MembershipPlan membershipPlan);
        Task<bool> DeleteAsync(int id);
        Task AddTierAsync(int planId, MembershipTier tier);
        Task UpdateTierAsync(MembershipTier tier);
        Task RemoveTierAsync(int tierId);
    }
}