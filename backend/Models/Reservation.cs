namespace SnookerClubApi.Models
{
    public class Reservation : BaseEntity
    {
        public int TableId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public DateTime ReservationTime { get; set; }
        public int Duration { get; set; }
        public string Status { get; set; } = "active";
        
        // Navigation properties
        public Table? Table { get; set; }
    }
}
