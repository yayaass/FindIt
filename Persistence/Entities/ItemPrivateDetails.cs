namespace FindIt.Persistence.Entities
{
    public class ItemPrivateDetails
    {
        public int ItemId { get; set; }

        public Item Item { get; set; }

        public string Contents { get; set; }

        public string DistinguishingMarks { get; set; }

        public string RecordedById { get; set; }

        public ApplicationUser RecordedBy { get; set; }

        public DateTime RecordedAt { get; set; }
    }
}