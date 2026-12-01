using FindIt.Business.Claims;
using FindIt.Business.Common;
using FindIt.Persistence.Entities;
using FindIt.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Tests.Unit
{
    // Task R7: unit tests of the claim workflow (FR6, FR7, FR8, FR12, ADR-006, ADR-007).
    public class ClaimServiceTests : IDisposable
    {
        private readonly TestDb _db = new TestDb();
        private readonly TestData _data;

        public ClaimServiceTests()
        {
            using var context = _db.CreateContext();
            _data = TestData.Seed(context);
        }

        public void Dispose() => _db.Dispose();

        private async Task<int> SubmitAsStudent(Actor? actor = null)
        {
            using var context = _db.CreateContext();
            var result = await new Services(context).Claims.SubmitAsync(_data.FoundItemId, "It has a zebra sticker under the battery.", actor ?? _data.StudentActor);
            Assert.True(result.Succeeded, result.Message);
            return result.Value;
        }

        [Fact]
        public async Task Submit_creates_a_pending_claim()
        {
            int claimId = await SubmitAsStudent();

            using var context = _db.CreateContext();
            Claim claim = await context.Claims.SingleAsync(c => c.Id == claimId);
            Assert.Equal(ClaimStatus.Pending, claim.Status);
            Assert.Equal(_data.Student.Id, claim.ClaimantId);
        }

        [Fact]
        public async Task Submit_for_a_lost_item_is_invalid()
        {
            using var context = _db.CreateContext();
            var result = await new Services(context).Claims.SubmitAsync(_data.LostItemId, "This is my lost phone report.", _data.Student2Actor);
            Assert.Equal(ResultStatus.Invalid, result.Status);
        }

        [Fact]
        public async Task Submit_twice_returns_conflict()
        {
            await SubmitAsStudent();
            using var context = _db.CreateContext();
            var result = await new Services(context).Claims.SubmitAsync(_data.FoundItemId, "Second claim for the same item.", _data.StudentActor);
            Assert.Equal(ResultStatus.Conflict, result.Status);
        }

        [Fact]
        public async Task Submit_by_security_is_forbidden_and_logged()
        {
            using var context = _db.CreateContext();
            var result = await new Services(context).Claims.SubmitAsync(_data.FoundItemId, "Officer trying to claim.", _data.OfficerActor);
            Assert.Equal(ResultStatus.Forbidden, result.Status);
            Assert.Equal(1, await context.AuditLogEntries.CountAsync(a => a.EntryType == AuditEntryType.AccessDenied));
        }

        [Fact]
        public async Task Approve_saves_claim_item_history_and_outbox_together()
        {
            int claimId = await SubmitAsStudent();

            using (var context = _db.CreateContext())
            {
                var result = await new Services(context).Claims.DecideAsync(claimId, ClaimDecision.Approve, "Sticker matches.", _data.OfficerActor);
                Assert.True(result.Succeeded, result.Message);
            }

            using var check = _db.CreateContext();
            Claim claim = await check.Claims.Include(c => c.Item).SingleAsync(c => c.Id == claimId);
            Assert.Equal(ClaimStatus.Approved, claim.Status);
            Assert.Equal("Sticker matches.", claim.DecisionReason);
            Assert.Equal(_data.Officer.Id, claim.DecidedById);
            Assert.NotNull(claim.DecidedAt);
            Assert.Equal(ItemStatus.ClaimApproved, claim.Item.Status);
            Assert.Equal(1, await check.AuditLogEntries.CountAsync(a => a.ClaimId == claimId && a.EntryType == AuditEntryType.ClaimDecided));

            OutboxEvent outbox = await check.OutboxEvents.SingleAsync(o => o.ClaimId == claimId);
            Assert.Equal(OutboxStatus.Pending, outbox.Status);
            Assert.Equal(_data.Student.Email, outbox.Recipient);
            Assert.NotEqual(Guid.Empty, outbox.MessageId);
        }

        [Fact]
        public async Task Reject_keeps_the_item_open_and_queues_an_email()
        {
            int claimId = await SubmitAsStudent();

            using (var context = _db.CreateContext())
            {
                var result = await new Services(context).Claims.DecideAsync(claimId, ClaimDecision.Reject, "Marks do not match.", _data.OfficerActor);
                Assert.True(result.Succeeded);
            }

            using var check = _db.CreateContext();
            Assert.Equal(ClaimStatus.Rejected, (await check.Claims.SingleAsync(c => c.Id == claimId)).Status);
            Assert.Equal(ItemStatus.Open, (await check.Items.SingleAsync(i => i.Id == _data.FoundItemId)).Status);
            Assert.Equal(1, await check.OutboxEvents.CountAsync(o => o.ClaimId == claimId));
        }

        [Fact]
        public async Task Deciding_an_already_decided_claim_returns_conflict_and_changes_nothing()
        {
            int claimId = await SubmitAsStudent();

            using (var context = _db.CreateContext())
            {
                await new Services(context).Claims.DecideAsync(claimId, ClaimDecision.Approve, "OK", _data.OfficerActor);
            }

            using (var context = _db.CreateContext())
            {
                var second = await new Services(context).Claims.DecideAsync(claimId, ClaimDecision.Reject, "Changed my mind", _data.OfficerActor);
                Assert.Equal(ResultStatus.Conflict, second.Status);
            }

            using var check = _db.CreateContext();
            Assert.Equal(ClaimStatus.Approved, (await check.Claims.SingleAsync(c => c.Id == claimId)).Status);
            Assert.Equal(1, await check.OutboxEvents.CountAsync(o => o.ClaimId == claimId));
        }

        [Fact]
        public async Task Decide_by_a_student_is_refused_inside_the_service()
        {
            int claimId = await SubmitAsStudent();

            using (var context = _db.CreateContext())
            {
                var result = await new Services(context).Claims.DecideAsync(claimId, ClaimDecision.Approve, "I approve myself", _data.StudentActor);
                Assert.Equal(ResultStatus.Forbidden, result.Status);
            }

            using var check = _db.CreateContext();
            Assert.Equal(ClaimStatus.Pending, (await check.Claims.SingleAsync(c => c.Id == claimId)).Status);
            Assert.Equal(ItemStatus.Open, (await check.Items.SingleAsync(i => i.Id == _data.FoundItemId)).Status);
            Assert.True(await check.AuditLogEntries.AnyAsync(a => a.EntryType == AuditEntryType.AccessDenied));
        }

        [Fact]
        public async Task Decide_without_a_reason_is_invalid()
        {
            int claimId = await SubmitAsStudent();
            using var context = _db.CreateContext();
            var result = await new Services(context).Claims.DecideAsync(claimId, ClaimDecision.Approve, "   ", _data.OfficerActor);
            Assert.Equal(ResultStatus.Invalid, result.Status);
        }

        [Fact]
        public async Task Approving_one_claim_rejects_the_rival_claims_in_the_same_transaction()
        {
            int mine = await SubmitAsStudent();
            int rival = await SubmitAsStudent(_data.Student2Actor);

            using (var context = _db.CreateContext())
            {
                var result = await new Services(context).Claims.DecideAsync(mine, ClaimDecision.Approve, "Verified", _data.OfficerActor);
                Assert.True(result.Succeeded);
            }

            using var check = _db.CreateContext();
            Claim rivalClaim = await check.Claims.SingleAsync(c => c.Id == rival);
            Assert.Equal(ClaimStatus.Rejected, rivalClaim.Status);
            Assert.False(string.IsNullOrEmpty(rivalClaim.DecisionReason));
            Assert.Equal(2, await check.OutboxEvents.CountAsync());
        }

        [Fact]
        public async Task Mark_returned_requires_an_approved_claim()
        {
            using var context = _db.CreateContext();
            var result = await new Services(context).Claims.MarkReturnedAsync(_data.FoundItemId, _data.OfficerActor);
            Assert.Equal(ResultStatus.Conflict, result.Status);
        }

        [Fact]
        public async Task Mark_returned_after_approval_closes_the_case_once()
        {
            int claimId = await SubmitAsStudent();
            using (var context = _db.CreateContext())
            {
                await new Services(context).Claims.DecideAsync(claimId, ClaimDecision.Approve, "OK", _data.OfficerActor);
            }

            using (var context = _db.CreateContext())
            {
                var first = await new Services(context).Claims.MarkReturnedAsync(_data.FoundItemId, _data.OfficerActor);
                Assert.True(first.Succeeded);
            }

            using (var context = _db.CreateContext())
            {
                var second = await new Services(context).Claims.MarkReturnedAsync(_data.FoundItemId, _data.OfficerActor);
                Assert.Equal(ResultStatus.Conflict, second.Status);
            }

            using var check = _db.CreateContext();
            Assert.Equal(ItemStatus.Returned, (await check.Items.SingleAsync(i => i.Id == _data.FoundItemId)).Status);
            Assert.Equal(1, await check.AuditLogEntries.CountAsync(a => a.EntryType == AuditEntryType.ItemReturned));
        }

        [Fact]
        public async Task A_student_sees_only_his_own_claims_FR12()
        {
            await SubmitAsStudent();
            await SubmitAsStudent(_data.Student2Actor);

            using var context = _db.CreateContext();
            List<MyClaimRow> mine = await new Services(context).Claims.GetMyClaimsAsync(_data.Student.Id);

            Assert.Single(mine);
            Assert.Equal(ClaimStatus.Pending, mine[0].Status);
        }

        [Fact]
        public async Task The_queue_is_for_security_only_and_lists_pending_claims()
        {
            await SubmitAsStudent();
            using var context = _db.CreateContext();
            var services = new Services(context);

            Assert.Equal(ResultStatus.Forbidden, (await services.Claims.GetPendingQueueAsync(_data.StudentActor)).Status);

            var queue = await services.Claims.GetPendingQueueAsync(_data.OfficerActor);
            Assert.Single(queue.Value!);
            Assert.True(queue.Value![0].HasPrivateDetails);
        }
    }
}
