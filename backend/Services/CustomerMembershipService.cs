using SnookerClubApi.Models;
using SnookerClubApi.Repositories;
using System;
using System.Threading.Tasks;

namespace SnookerClubApi.Services
{
    public class CustomerMembershipService : ICustomerMembershipService
    {
        private readonly ICustomerMembershipRepository _membershipRepository;
        private readonly IMembershipPlanRepository _planRepository;
        private readonly ICustomerRepository _customerRepository;

        public CustomerMembershipService(
            ICustomerMembershipRepository membershipRepository,
            IMembershipPlanRepository planRepository,
            ICustomerRepository customerRepository)
        {
            _membershipRepository = membershipRepository;
            _planRepository = planRepository;
            _customerRepository = customerRepository;
        }

        public async Task<CustomerMembership> ActivateMembershipAsync(int customerId, int planId)
        {
            var customer = await _customerRepository.GetByIdAsync(customerId) 
                ?? throw new ArgumentException("Customer not found");
            
            var plan = await _planRepository.GetByIdAsync(planId) 
                ?? throw new ArgumentException("Membership plan not found");
            
            var existingMembership = await _membershipRepository.GetActiveMembershipAsync(customerId);
            if (existingMembership != null)
            {
                throw new InvalidOperationException("Customer already has an active membership");
            }
            
            var membership = new CustomerMembership
            {
                CustomerId = customerId,
                MembershipPlanId = planId,
                StartDate = DateTime.UtcNow,
                ExpiryDate = CalculateExpiryDate(plan),
                IsActive = true
            };
            
            return await _membershipRepository.CreateAsync(membership);
        }

        public async Task<bool> DeactivateMembershipAsync(int customerId)
        {
            var membership = await _membershipRepository.GetActiveMembershipAsync(customerId);
            if (membership == null) return false;
            
            membership.IsActive = false;
            await _membershipRepository.UpdateAsync(membership);
            return true;
        }

        public async Task<CustomerMembership> RecordSessionAsync(int customerId)
        {
            var membership = await _membershipRepository.GetActiveMembershipAsync(customerId)
                ?? throw new InvalidOperationException("No active membership found");
            
            membership.GamesPlayed++;
            //await CheckForTierUpgrade(membership);
            return await _membershipRepository.UpdateAsync(membership);
        }

        public async Task<CustomerMembership> GetActiveMembershipAsync(int customerId)
        {
            return await _membershipRepository.GetActiveMembershipAsync(customerId);
        }

        // public async Task<CustomerMembership> UpgradeTierAsync(int customerId)
        // {
        //     var membership = await _membershipRepository.GetActiveMembershipAsync(customerId)
        //         ?? throw new InvalidOperationException("No active membership found");
            
        //     // Tier upgrade logic
        //     var nextTier = await _membershipRepository.GetNextTierAsync(membership);
        //     if (nextTier != null)
        //     {
        //         membership.CurrentTierId = nextTier.Id;
        //         return await _membershipRepository.UpdateAsync(membership);
        //     }
            
        //     throw new InvalidOperationException("No higher tier available");
        // }

        private DateTime CalculateExpiryDate(MembershipPlan plan)
        {
            return plan.BillingPeriod switch
            {
                BillingPeriod.Monthly => DateTime.UtcNow.AddMonths(plan.BillingInterval),
                BillingPeriod.Yearly => DateTime.UtcNow.AddYears(plan.BillingInterval),
                _ => throw new ArgumentException("Invalid billing period")
            };
        }

        public Task<CustomerMembership> UpgradeTierAsync(int customerId)
        {
            throw new NotImplementedException();
        }

        public async Task UpdateTierAsync(int customerMembershipId, int newTierId)
        {
            var membership = await _membershipRepository.GetByIdAsync(customerMembershipId)
                ?? throw new ArgumentException("Membership not found");
            
            membership.CurrentTierId = newTierId;
            await _membershipRepository.UpdateAsync(membership);
        }

        // private async Task CheckForTierUpgrade(CustomerMembership membership)
        // {
        //     var nextTier = await _membershipRepository.GetNextTierAsync(membership);
        //     if (nextTier != null && membership.GamesPlayed >= nextTier.GamesRequired)
        //     {
        //         membership.CurrentTierId = nextTier.Id;
        //         await _membershipRepository.UpdateAsync(membership);
        //     }
        // }
    }
}