namespace SnookerClubApi.Models
{
    public class CustomerMembership : BaseEntity
    {
        public int CustomerId { get; set; }
        public int MembershipPlanId { get; set; }
        
        // Membership Status
        public DateTime StartDate { get; set; }
        public DateTime ExpiryDate { get; set; }
        public bool IsActive { get; set; }
        
        // Tier Tracking
        public int? CurrentTierId { get; set; }
        public int GamesPlayed { get; set; } = 0;
        
        // Navigation Properties
        public Customer? Customer { get; set; }
        public MembershipPlan? MembershipPlan { get; set; }
        public MembershipTier? CurrentTier { get; set; }
    }
}
