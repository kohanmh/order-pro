using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public sealed class SalesLineProduct : Entity
{
    private SalesLineProduct()
    {
    }

    public Guid Id { get; private set; }
    public Guid SalesLineId { get; private set; }
    public Guid ProductId { get; private set; }

    public SalesLine SalesLine { get; private set; } = null!;

    public static SalesLineProduct Create(Guid salesLineId, Guid productId) =>
        new()
        {
            Id = Guid.NewGuid(),
            SalesLineId = salesLineId,
            ProductId = productId
        };
}
