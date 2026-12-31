using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public sealed class SalesLineProduct : Entity<Guid>
{
    private SalesLineProduct()
    {
    }

    private SalesLineProduct(Guid id, Guid salesLineId, Guid productId)
        : base(id)
    {
        SalesLineId = salesLineId;
        ProductId = productId;
    }

    public Guid SalesLineId { get; private set; }
    public Guid ProductId { get; private set; }

    public SalesLine SalesLine { get; private set; } = null!;

    public static SalesLineProduct Create(Guid salesLineId, Guid productId) =>
        new(Guid.NewGuid(), salesLineId, productId);
}
