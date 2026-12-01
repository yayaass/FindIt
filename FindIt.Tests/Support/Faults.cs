using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FindIt.Tests.Support
{
    // QAS4 point B ("during step 13"): one SQL command inside the SaveChanges transaction fails,
    // exactly like a lost database connection in the middle of the transaction.
    public sealed class FailingCommandInterceptor : DbCommandInterceptor
    {
        private readonly string _target;

        public FailingCommandInterceptor(string commandTextFragment)
        {
            _target = commandTextFragment;
        }

        public bool Armed { get; set; } = true;

        public int Fired { get; private set; }

        private void MaybeFail(DbCommand command)
        {
            if (Armed && command.CommandText.Contains(_target, StringComparison.OrdinalIgnoreCase))
            {
                Fired++;
                throw new InjectedFaultException($"Connection lost while running: {_target} (QAS4 point B).");
            }
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            MaybeFail(command);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            MaybeFail(command);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            MaybeFail(command);
            return base.NonQueryExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            MaybeFail(command);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    // QAS4 point C ("after step 13"): the COMMIT succeeds, then the server fails before the answer
    // reaches the officer.
    public sealed class FailAfterCommitInterceptor : DbTransactionInterceptor
    {
        public bool Armed { get; set; } = true;

        public int Fired { get; private set; }

        public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
        {
            base.TransactionCommitted(transaction, eventData);
            Fail();
        }

        public override async Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            await base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
            Fail();
        }

        private void Fail()
        {
            if (Armed)
            {
                Fired++;
                throw new InjectedFaultException("Server crashed after COMMIT (QAS4 point C).");
            }
        }
    }
}
