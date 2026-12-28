using SnookerClubApi.Models;
using SnookerClubApi.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SnookerClubApi.Services
{
    public class CustomerService : ICustomerService
    {
        private readonly ICustomerRepository _customerRepository;
        private readonly ICustomerMembershipRepository _membershipRepository;
        private readonly IMembershipPlanRepository _planRepository;

        public CustomerService(
            ICustomerRepository customerRepository,
            ICustomerMembershipRepository membershipRepository,
            IMembershipPlanRepository planRepository)
        {
            _customerRepository = customerRepository;
            _membershipRepository = membershipRepository;
            _planRepository = planRepository;
        }

        public async Task<Customer> CreateCustomerAsync(Customer customer)
        {
            // Validate phone number uniqueness
            var existing = await _customerRepository.GetByPhoneAsync(customer.Phone);
            if (existing != null)
            {
                throw new InvalidOperationException("Customer with this phone number already exists");
            }

            customer.IsActive = true;
            return await _customerRepository.CreateAsync(customer);
        }

        public async Task<Customer> GetCustomerWithMembershipAsync(int id)
        {
            var customer = await _customerRepository.GetByIdAsync(id);
            if (customer == null) return null;

            customer.Memberships = new List<CustomerMembership>();
            var activeMembership = await _membershipRepository.GetActiveMembershipAsync(id);
            if (activeMembership != null)
            {
                customer.Memberships.Add(activeMembership);
            }

            return customer;
        }

        public async Task<CustomerMembership> ActivateMembershipAsync(int customerId, int planId)
        {
            // Verify customer exists
            var customer = await _customerRepository.GetByIdAsync(customerId);
            if (customer == null)
            {
                throw new ArgumentException("Customer not found");
            }

            // Verify plan exists
            var plan = await _planRepository.GetByIdAsync(planId);
            if (plan == null)
            {
                throw new ArgumentException("Membership plan not found");
            }

            // Deactivate any existing membership
            var currentMembership = await _membershipRepository.GetActiveMembershipAsync(customerId);
            if (currentMembership != null)
            {
                await _membershipRepository.DeactivateMembershipAsync(currentMembership.Id);
            }

            // Activate new membership
            await _membershipRepository.ActivateMembershipAsync(customerId, planId);
            
            // Get the newly created membership
            return await _membershipRepository.GetActiveMembershipAsync(customerId);
        }

        public async Task<bool> DeactivateMembershipAsync(int customerId)
        {
            var membership = await _membershipRepository.GetActiveMembershipAsync(customerId);
            if (membership == null)
            {
                return false;
            }

            return await _membershipRepository.DeactivateMembershipAsync(membership.Id);
        }

        public async Task<CustomerMembership> RecordCustomerSessionAsync(int customerId)
        {
            var membership = await _membershipRepository.GetActiveMembershipAsync(customerId);
            if (membership == null)
            {
                throw new InvalidOperationException("Customer has no active membership");
            }

            // Record the game played
            await _membershipRepository.RecordGamePlayedAsync(membership.Id);

            // Get the updated membership
            var updatedMembership = await _membershipRepository.GetByIdAsync(membership.Id);

            // Check for tier upgrades if plan supports it
            var plan = await _planRepository.GetByIdAsync(membership.MembershipPlanId);
            if (plan?.HasTieredBenefits == true)
            {
                await CheckForTierUpgrade(updatedMembership);
            }

            return updatedMembership;
        }

        public async Task<IEnumerable<Customer>> SearchCustomersAsync(string query)
        {
            return await _customerRepository.SearchAsync(query);
        }

        private async Task CheckForTierUpgrade(CustomerMembership membership)
        {
            var tiers = (await _planRepository.GetByIdAsync(membership.MembershipPlanId))?.Tiers;
            if (tiers == null) return;

            var nextTier = tiers
                .Where(t => t.GamesRequired > membership.GamesPlayed)
                .OrderBy(t => t.GamesRequired)
                .FirstOrDefault();

            if (nextTier != null && membership.GamesPlayed >= nextTier.GamesRequired)
            {
                await _membershipRepository.UpdateTierAsync(membership.Id, nextTier.Id);
            }
        }
    }
}