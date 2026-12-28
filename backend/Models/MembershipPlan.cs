namespace SnookerClubApi.Models
{
    public class MembershipPlan : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        
        // Billing Configuration
        public BillingPeriod BillingPeriod { get; set; } = BillingPeriod.Monthly;
        public int BillingInterval { get; set; } = 1; // Number of months/years
        
        // Discount Configuration
        public decimal BaseDiscountPercentage { get; set; }
        public bool HasTieredBenefits { get; set; } = false;
        
        // Membership Details
        public decimal Fee { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime? ActivationDate { get; set; }
        
        // Navigation Properties
        public ICollection<MembershipTier>? Tiers { get; set; }
        public ICollection<CustomerMembership>? CustomerMemberships { get; set; }
    }

    public enum BillingPeriod
    {
        Monthly,
        Yearly
    }
}
