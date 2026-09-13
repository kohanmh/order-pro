using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public sealed class Order : Entity
{
    private Order() { }
    private Order(Guid id, Guid customerId, DateTime createdAtUtc)
    {
        Id = id;
        CustomerId = customerId;
        CreatedAtUtc = createdAtUtc;
        Status = OrderStatus.Draft;
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public OrderStatus Status { get; private set; }

    public static Order Create(Guid id, Guid customerId, DateTime createdAtUtc)
    {
        return new Order(id, customerId, createdAtUtc);
    }
}