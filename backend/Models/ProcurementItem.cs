namespace SnookerClubApi.Models
{
    public class ProcurementItem : BaseEntity
    {
        public int ProcurementId { get; set; }
        public int ItemId { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public string? Notes { get; set; }
        
        // Navigation properties
        public Procurement? Procurement { get; set; }
        public Item? Item { get; set; }
    }
}
