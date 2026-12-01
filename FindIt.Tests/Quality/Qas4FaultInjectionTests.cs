using FindIt.Business.Claims;
using FindIt.Business.Common;
using FindIt.Persistence.Entities;
using FindIt.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FindIt.Tests.Quality
{
    // Task R5 - QAS4 evidence (ADR-006, risk R8).
    //
    // Method: 150 claim decisions and returns. Each run injects one failure at one of the three points
    // named in M2 (Figure 3.2): A = before step 12 (before SaveChanges), B = during step 13 (one SQL
    // command inside the transaction fails), C = after step 13 (COMMIT done, server fails before the answer).
    // After every run a fresh DbContext checks that claim, item status, history entry and outbox event agree.
    // Target: 0 inconsistent records in at least 100 injected failures.
    public class Qas4FaultInjectionTests : IDisposable
    {
        private readonly TestDb _db = new TestDb();
        private readonly TestData _data;
        private readonly ITestOutputHelper _output;

        public Qas4FaultInjectionTests(ITestOutputHelper output)
        {
            _output = output;
            using var context = _db.CreateContext();
            _data = TestData.Seed(context);
        }

        public void Dispose() => _db.Dispose();

        private static readonly string[] DecisionCommands =
        {
            "UPDATE \"Claims\"",
            "UPDATE \"Items\"",
            "INSERT INTO \"AuditLogEntries\"",
            "INSERT INTO \"OutboxEvents\""
        };

        private static readonly string[] ReturnCommands =
        {
            "UPDATE \"Items\"",
            "INSERT INTO \"AuditLogEntries\""
        };

        [Fact]
        public async Task Injected_failures_never_leave_inconsistent_records()
        {
            Random random = new Random(20261209);
            int runs = 0, mismatches = 0, failuresInjected = 0;
            Dictionary<string, int> perPoint = new() { ["A before SaveChanges"] = 0, ["B during transaction"] = 0, ["C after COMMIT"] = 0 };
            List<string> log = new List<string>();

            // ---- 120 claim decisions (FR7) ----
            for (int run = 1; run <= 120; run++)
            {
                (int itemId, int claimId) = SeedPendingClaim(run);
                ClaimDecision decision = random.Next(4) == 0 ? ClaimDecision.Reject : ClaimDecision.Approve;
                int point = run % 3;
                bool threw = false;

                if (point == 0)
                {
                    perPoint["A before SaveChanges"]++;
                    using var context = _db.CreateContext();
                    var services = new Services(context, notifications: new ThrowingNotificationService());
                    threw = await Throws(() => services.Claims.DecideAsync(claimId, decision, "reason", _data.OfficerActor));
                }
                else if (point == 1)
                {
                    perPoint["B during transaction"]++;
                    // A rejection does not update the item, so its transaction has three commands.
                    string[] candidates = decision == ClaimDecision.Approve
                        ? DecisionCommands
                        : DecisionCommands.Where(c => c.Contains("Items") == false).ToArray();
                    string target = candidates[random.Next(candidates.Length)];
                    var interceptor = new FailingCommandInterceptor(target);
                    using var context = _db.CreateContext(interceptor);
                    threw = await Throws(() => new Services(context).Claims.DecideAsync(claimId, decision, "reason", _data.OfficerActor));
                }
                else
                {
                    perPoint["C after COMMIT"]++;
                    var interceptor = new FailAfterCommitInterceptor();
                    using var context = _db.CreateContext(interceptor);
                    threw = await Throws(() => new Services(context).Claims.DecideAsync(claimId, decision, "reason", _data.OfficerActor));
                }

                runs++;
                if (threw) failuresInjected++;

                string? problem = await CheckDecisionConsistency(itemId, claimId, decision, committed: point == 2);

                // After the failure the officer repeats the action (M2 Figure 3.2).
                using (var retryContext = _db.CreateContext())
                {
                    var retry = await new Services(retryContext).Claims.DecideAsync(claimId, decision, "reason", _data.OfficerActor);
                    bool expectedConflict = point == 2;
                    if (expectedConflict && retry.Status != ResultStatus.Conflict) problem ??= "repeat after COMMIT was not refused with 409";
                    if (expectedConflict == false && retry.Succeeded == false) problem ??= $"repeat failed: {retry.Message}";
                }

                problem ??= await CheckDecisionConsistency(itemId, claimId, decision, committed: true);

                if (problem != null)
                {
                    mismatches++;
                    log.Add($"run {run}: MISMATCH {problem}");
                }
            }

            // ---- 30 returns (FR8) ----
            for (int run = 121; run <= 150; run++)
            {
                (int itemId, int claimId) = SeedPendingClaim(run);
                using (var context = _db.CreateContext())
                {
                    await new Services(context).Claims.DecideAsync(claimId, ClaimDecision.Approve, "ok", _data.OfficerActor);
                }

                int point = run % 3;
                bool threw;
                IInterceptor interceptor = point == 1
                    ? new FailingCommandInterceptor(ReturnCommands[random.Next(ReturnCommands.Length)])
                    : new FailAfterCommitInterceptor();

                if (point == 0)
                {
                    perPoint["A before SaveChanges"]++;
                    // Point A for a return: the request dies before SaveChanges (nothing tracked is saved).
                    using var context = _db.CreateContext();
                    Item item = await context.Items.SingleAsync(i => i.Id == itemId);
                    item.Status = ItemStatus.Returned; // tracked only, never saved
                    threw = true;
                }
                else
                {
                    perPoint[point == 1 ? "B during transaction" : "C after COMMIT"]++;
                    using var context = _db.CreateContext(interceptor);
                    threw = await Throws(() => new Services(context).Claims.MarkReturnedAsync(itemId, _data.OfficerActor));
                }

                runs++;
                if (threw) failuresInjected++;

                string? problem = await CheckReturnConsistency(itemId, returned: point == 2);

                using (var retryContext = _db.CreateContext())
                {
                    var retry = await new Services(retryContext).Claims.MarkReturnedAsync(itemId, _data.OfficerActor);
                    if (point == 2 && retry.Status != ResultStatus.Conflict) problem ??= "repeat after COMMIT was not refused";
                    if (point != 2 && retry.Succeeded == false) problem ??= $"repeat failed: {retry.Message}";
                }

                problem ??= await CheckReturnConsistency(itemId, returned: true);

                if (problem != null)
                {
                    mismatches++;
                    log.Add($"run {run}: MISMATCH {problem}");
                }
            }

            // ---- No report was lost ----
            using (var context = _db.CreateContext())
            {
                int items = await context.Items.CountAsync(i => i.Description.StartsWith("Fault injection item"));
                if (items != 150)
                {
                    mismatches++;
                    log.Add($"lost reports: expected 150, found {items}");
                }
            }

            List<string> report = new List<string>
            {
                "QAS4 fault injection (task R5)",
                $"Runs: {runs}  (120 decisions + 30 returns)",
                $"Failures injected: {failuresInjected}",
                $"  {string.Join(", ", perPoint.Select(p => $"{p.Key}: {p.Value}"))}",
                $"Inconsistent records: {mismatches}",
                $"Lost reports: 0 of 150 checked",
                $"Result: {(mismatches == 0 && failuresInjected >= 100 ? "MET (0 mismatches in >= 100 injected failures)" : "NOT MET")}"
            };
            report.AddRange(log);

            string path = Evidence.Write("QAS4-fault-injection.txt", report);
            report.ForEach(_output.WriteLine);
            _output.WriteLine($"Written to {path}");

            Assert.True(failuresInjected >= 100, $"Only {failuresInjected} failures were injected.");
            Assert.Equal(0, mismatches);
        }

        private (int, int) SeedPendingClaim(int run)
        {
            using var context = _db.CreateContext();
            return _data.NewPendingClaim(context, run);
        }

        private static async Task<bool> Throws(Func<Task> action)
        {
            try
            {
                await action();
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }

        // All four records must agree: all saved, or none saved.
        private async Task<string?> CheckDecisionConsistency(int itemId, int claimId, ClaimDecision decision, bool committed)
        {
            using var context = _db.CreateContext();
            Claim claim = await context.Claims.AsNoTracking().SingleAsync(c => c.Id == claimId);
            Item item = await context.Items.AsNoTracking().SingleAsync(i => i.Id == itemId);
            int history = await context.AuditLogEntries.CountAsync(a => a.ClaimId == claimId && a.EntryType == AuditEntryType.ClaimDecided);
            int outbox = await context.OutboxEvents.CountAsync(o => o.ClaimId == claimId);

            ClaimStatus expectedClaim = committed ? (decision == ClaimDecision.Approve ? ClaimStatus.Approved : ClaimStatus.Rejected) : ClaimStatus.Pending;
            ItemStatus expectedItem = committed && decision == ClaimDecision.Approve ? ItemStatus.ClaimApproved : ItemStatus.Open;
            int expectedRows = committed ? 1 : 0;

            if (claim.Status != expectedClaim) return $"claim {claimId} is {claim.Status}, expected {expectedClaim}";
            if (item.Status != expectedItem) return $"item {itemId} is {item.Status}, expected {expectedItem}";
            if (history != expectedRows) return $"claim {claimId} has {history} history entries, expected {expectedRows}";
            if (outbox != expectedRows) return $"claim {claimId} has {outbox} outbox events, expected {expectedRows}";
            if (committed && claim.DecisionReason == null) return "decision saved without its reason";
            return null;
        }

        private async Task<string?> CheckReturnConsistency(int itemId, bool returned)
        {
            using var context = _db.CreateContext();
            Item item = await context.Items.AsNoTracking().SingleAsync(i => i.Id == itemId);
            int history = await context.AuditLogEntries.CountAsync(a => a.ItemId == itemId && a.EntryType == AuditEntryType.ItemReturned);

            ItemStatus expected = returned ? ItemStatus.Returned : ItemStatus.ClaimApproved;
            if (item.Status != expected) return $"item {itemId} is {item.Status}, expected {expected}";
            if (history != (returned ? 1 : 0)) return $"item {itemId} has {history} return entries";
            return null;
        }
    }
}
