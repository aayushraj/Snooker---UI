namespace SnookerClubApi.Models
{
    public class BillItem : BaseEntity
    {
        public int BillId { get; set; }
        public int? ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public string ItemType { get; set; } = string.Empty; // session, food, accessory, etc.
        
        // Navigation properties
        public Bill? Bill { get; set; }
        public Item? Item { get; set; }
    }
}
