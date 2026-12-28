namespace SnookerClubApi.Models
{
    public class ItemCategory : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public string? ImageUrl { get; set; }
        
        // Navigation properties
        public ICollection<Item>? Items { get; set; }
    }
}
