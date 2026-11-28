namespace OrderPro.BuildingBlocks.Domain;

public interface IAggregateRoot
{
    IReadOnlyCollection<IDomainEvent> DomainEvents();
    void ClearDomainEvents();
}