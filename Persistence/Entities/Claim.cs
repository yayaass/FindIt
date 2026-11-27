namespace FindIt.Persistence.Entities
{
    public class Claim
    {
        public int Id { get; set; }

        public int ItemId { get; set; }

        public Item Item { get; set; }

        public string ClaimantId { get; set; }

        public ApplicationUser Claimant { get; set; }

        public string ProofDescription { get; set; }

        public ClaimStatus Status { get; set; }

        public string? DecisionReason { get; set; }

        public string? DecidedById { get; set; }

        public ApplicationUser? DecidedBy { get; set; }

        public DateTime? DecidedAt { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}