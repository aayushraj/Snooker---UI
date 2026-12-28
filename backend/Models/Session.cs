namespace SnookerClubApi.Models
{
    public class Session : BaseEntity
    {
        public int TableId { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public string? MembershipPlan { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public int PausedTime { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal Discount { get; set; }
        public string Status { get; set; } = "active";
        
        // Navigation properties
        public Table? Table { get; set; }
        public Customer? Customer { get; set; }
        public Bill? Bill { get; set; }
    }
}
