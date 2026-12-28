namespace SnookerClubApi.Models
{
    public class Procurement : BaseEntity
    {
        public string SupplierName { get; set; } = string.Empty;
        public string SupplierContact { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = "pending"; // pending, ordered, delivered, cancelled
        public string? Notes { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string? InvoiceNumber { get; set; }
        
        // Navigation properties
        public ICollection<ProcurementItem>? ProcurementItems { get; set; }
    }
}
