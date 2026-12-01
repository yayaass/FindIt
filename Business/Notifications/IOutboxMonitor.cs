namespace FindIt.Business.Notifications
{
    // Read-only view of the outbox for the administrator's System page (ADR-009), plus the
    // switch that simulates an email outage for the QAS5 demonstration.
    public interface IOutboxMonitor
    {
        Task<OutboxStats> GetStatsAsync();

        Task<List<OutboxEventRow>> GetRecentAsync(int count);

        bool OutageSimulationAllowed { get; }

        bool OutageSimulated { get; }

        string EmailMode { get; }

        void SetOutage(bool isOn);

        // Makes every Pending event due now (useful after an outage, so the demo does not wait for the back-off).
        Task<int> RetryNowAsync();
    }

    public record OutboxStats(int Pending, int Sent, int Failed, DateTime? OldestPendingAt);

    public record OutboxEventRow(
        int Id,
        Guid MessageId,
        int ClaimId,
        string Recipient,
        FindIt.Persistence.Entities.OutboxStatus Status,
        int Attempts,
        DateTime NextAttemptAt,
        DateTime? SentAt);
}
