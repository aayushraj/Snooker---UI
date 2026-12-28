namespace SnookerClubApi.Models
{
    public class Customer : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string MembershipPlan { get; set; } = "walk-in";
        public int TotalSessions { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTime? MembershipExpiryDate { get; set; }
        public bool IsActive { get; set; } = true;
        
        // Navigation properties
        public ICollection<CustomerMembership>? Memberships { get; set; }
        public ICollection<Session>? Sessions { get; set; }
        public ICollection<Order>? Orders { get; set; }
        public ICollection<Bill>? Bills { get; set; }
    }
}
