using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal sealed class UnifiedDomainOutboxInterceptor<TDbContext>(ModuleMessagingRoutes routes) : SaveChangesInterceptor
    where TDbContext : DbContext
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stage(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stage(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Stage(DbContext? context)
    {
        if (context is not TDbContext db)
        {
            return;
        }

        EntityEntry<IAggregateRoot>[] entries = [.. db.ChangeTracker.Entries<IAggregateRoot>()];
        foreach (EntityEntry<IAggregateRoot> entry in entries)
        {
            foreach (IDomainEvent domainEvent in entry.Entity.DomainEvents())
            {
                Type type = domainEvent.GetType();
                if (routes.Domain.ContainsKey(type))
                {
                    db.Set<OutboxMessage>().Add(new OutboxMessage
                    {
                        Id = domainEvent.Id,
                        EventId = domainEvent.Id,
                        EventKind = EventKind.Domain,
                        Type = type.FullName!,
                        ContractVersion = 1,
                        Content = JsonSerializer.Serialize(domainEvent, type, ModuleOutboxContracts.Serializer),
                        SourceModule = routes.Module,
                        Status = OutboxStatus.Pending
                    });
                }
                else
                {
                    UnifiedMessagingDiagnostics.UnhandledDomainEvents.Add(1, new KeyValuePair<string, object?>("module", routes.Module));
                }
            }

            entry.Entity.ClearDomainEvents();
        }
    }
}
