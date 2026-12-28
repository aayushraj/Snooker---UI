namespace SnookerClubApi.Models
{
    public class OrderItem : BaseEntity
    {
        public int OrderId { get; set; }
        public int ItemId { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public string? Notes { get; set; }
        
        // Navigation properties
        public Order? Order { get; set; }
        public Item? Item { get; set; }
    }
}
