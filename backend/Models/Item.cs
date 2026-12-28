namespace SnookerClubApi.Models
{
    public class Item : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public decimal Price { get; set; }
        public decimal CostPrice { get; set; }
        public int StockQuantity { get; set; }
        public int MinimumStock { get; set; }
        public string Unit { get; set; } = string.Empty; // pieces, kg, etc.
        public bool IsActive { get; set; } = true;
        public bool IsAccessory { get; set; } = false; // For customer accessories like sticks, gloves
        public string? ImageUrl { get; set; }
        public string? Barcode { get; set; }
        
        // Navigation properties
        public ItemCategory? Category { get; set; }
        public ICollection<OrderItem>? OrderItems { get; set; }
        public ICollection<ProcurementItem>? ProcurementItems { get; set; }
    }
}
