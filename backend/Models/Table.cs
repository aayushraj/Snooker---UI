namespace SnookerClubApi.Models
{
    public class Table : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = "available";
        public string Location { get; set; } = string.Empty;
        public decimal HourlyRate { get; set; }
        public Session? CurrentSession { get; set; }
        public Reservation? Reservation { get; set; }
    }
}
