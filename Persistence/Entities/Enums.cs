namespace FindIt.Persistence.Entities
{
    public enum ItemType
    {
        Lost,
        Found
    }

    public enum ItemStatus
    {
        Open,
        ClaimApproved,
        Returned
    }

    public enum ClaimStatus
    {
        Pending,
        Approved,
        Rejected
    }

    public enum AuditEntryType
    {
        AccessDenied,
        ClaimDecided,
        ItemReturned,
        EmailFailed
    }

    public enum OutboxEventType
    {
        ClaimDecided
    }

    public enum OutboxStatus
    {
        Pending,
        Sent,
        Failed
    }
}