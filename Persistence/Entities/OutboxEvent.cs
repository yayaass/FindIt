namespace FindIt.Persistence.Entities
{
    public class OutboxEvent
    {
        public int Id { get; set; }

        public Guid MessageId { get; set; }

        public OutboxEventType Type { get; set; }

        public int ClaimId { get; set; }

        public Claim Claim { get; set; }

        public string Recipient { get; set; }

        public OutboxStatus Status { get; set; }

        public int Attempts { get; set; }

        public DateTime NextAttemptAt { get; set; }

        public DateTime? SentAt { get; set; }
    }
}