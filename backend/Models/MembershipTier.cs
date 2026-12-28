namespace SnookerClubApi.Models
{
    public class MembershipTier
    {
        public int Id { get; set; }
        public int MembershipPlanId { get; set; }
        
        // Tier Configuration
        public string Name { get; set; } = string.Empty;
        public int GamesRequired { get; set; }
        public decimal AdditionalDiscount { get; set; }
        public string? GiftDescription { get; set; }
        
        // Navigation Property
        public MembershipPlan? MembershipPlan { get; set; }
    }
}
