namespace FindIt.Persistence.Entities
{
    public class AuditLogEntry
    {
        public int Id { get; set; }

        public AuditEntryType EntryType { get; set; }

        public string? ActorId { get; set; }

        public ApplicationUser? Actor { get; set; }

        public int? ClaimId { get; set; }

        public int? ItemId { get; set; }

        public string Detail { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}