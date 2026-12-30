using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.Import;

namespace OrderPro.Modules.Customers.Infrastructure.Database.Commands;

internal sealed class CustomersBulkImportSession(CustomersDbContext context,
    CommandRepositoryContext<CustomersDbContext> commands) : ICustomersBulkImportSession
{
    private bool chunkActive;

    public Task AcquireWriteLockAsync(CancellationToken cancellationToken) =>
        chunkActive ? commands.AcquireImportWriteLockAsync(cancellationToken)
            : throw new InvalidOperationException("An active import chunk is required.");

    public IDisposable BeginChunk()
    {
        if (chunkActive || context.Database.CurrentTransaction is not null
            || System.Transactions.Transaction.Current is not null || context.ChangeTracker.HasChanges()
            || context.ChangeTracker.Entries<IAggregateRoot>().Any(entry => entry.Entity.DomainEvents().Count != 0))
        {
            throw new InvalidOperationException("An import chunk must own all pending changes in its context.");
        }

        chunkActive = true;
        return new Chunk(this);
    }

    private void EndChunk()
    {
        context.ChangeTracker.Clear();
        chunkActive = false;
    }

    private sealed class Chunk(CustomersBulkImportSession session) : IDisposable
    {
        private CustomersBulkImportSession? owner = session;

        public void Dispose()
        {
            CustomersBulkImportSession? active = owner;
            owner = null;
            active?.EndChunk();
        }
    }
}
