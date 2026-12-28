namespace SnookerClubApi.Models
{
    public class Order : BaseEntity
    {
        public int? TableId { get; set; } // Made nullable for orders without table
        public int? CustomerId { get; set; } // Added customer relationship
        public string? CustomerName { get; set; }
        public string Items { get; set; } = string.Empty; // JSON string for backward compatibility
        public decimal Total { get; set; }
        public string Status { get; set; } = "pending";
        public string OrderType { get; set; } = "table"; // table, takeaway, delivery
        
        // Navigation properties
        public Table? Table { get; set; }
        public Customer? Customer { get; set; }
        public ICollection<OrderItem>? OrderItems { get; set; }
    }
}
