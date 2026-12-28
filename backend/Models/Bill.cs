namespace SnookerClubApi.Models
{
    public class Bill : BaseEntity
    {
        public int? SessionId { get; set; }
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public decimal SubTotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string Status { get; set; } = "pending"; // pending, paid, cancelled
        public DateTime? PaidDate { get; set; }
        public string? Notes { get; set; }
        public string? MembershipPlan { get; set; }
        public decimal MembershipDiscount { get; set; }
        
        // Navigation properties
        public Session? Session { get; set; }
        public Customer? Customer { get; set; }
        public ICollection<BillItem>? BillItems { get; set; }
    }
}
