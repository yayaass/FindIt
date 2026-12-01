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

    // Stored as text (max 30 characters), so new values need no migration.
    public enum AuditEntryType
    {
        AccessDenied,
        ClaimDecided,
        ItemReturned,
        EmailFailed,
        ClaimSubmitted,
        ReportCreated,
        PrivateDetailsRecorded,
        CategoryChanged,
        UserChanged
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
