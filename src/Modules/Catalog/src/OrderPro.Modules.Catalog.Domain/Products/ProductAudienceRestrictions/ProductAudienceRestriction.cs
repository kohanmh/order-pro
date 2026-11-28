using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.Products.ProductAudienceRestrictions;

public sealed class ProductAudienceRestriction
{
    private ProductAudienceRestriction()
    {
    }

    private ProductAudienceRestriction(Guid id, Guid productId, CatalogAudienceKind kind, Guid audienceId)
    {
        Id = id;
        ProductId = productId;
        Kind = kind;
        AudienceId = audienceId;
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public CatalogAudienceKind Kind { get; private set; }
    public Guid AudienceId { get; private set; }

    public Product Product { get; private set; } = null!;

    public static ProductAudienceRestriction Create(Guid productId, CatalogAudienceKind kind, Guid audienceId)
    {
        return new ProductAudienceRestriction(Guid.NewGuid(), productId, kind, audienceId);
    }
}
