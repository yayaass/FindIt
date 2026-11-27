using System.Security.Claims;

namespace FindIt.Persistence.Entities
{
    public class Item
    {
        public int Id { get; set; }

        public ItemType Type { get; set; }

        public int CategoryId { get; set; }

        public Category Category { get; set; }

        public string Description { get; set; }

        public string Location { get; set; }

        public DateTime EventDate { get; set; }

        public string? PhotoFileName { get; set; }

        public ItemStatus Status { get; set; }

        public string ReportedById { get; set; }

        public ApplicationUser ReportedBy { get; set; }

        public DateTime CreatedAt { get; set; }

        public ItemPrivateDetails? PrivateDetails { get; set; }

        public List<Claim> Claims { get; set; }
    }
}