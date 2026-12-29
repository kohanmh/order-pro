
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.Products.ProductImages;

public sealed class ProductImage : Entity<Guid>
{
    private ProductImage()
    {
    }

    private ProductImage(
        Guid id,
        Guid productId,
        string imagePath,
        string? altText,
        bool isPrimary,
        int sortOrder)
        : base(id)
    {
        ProductId = productId;
        ImagePath = imagePath.Trim();
        AltText = (altText ?? string.Empty).Trim();
        IsPrimary = isPrimary;
        SortOrder = sortOrder;
    }

    public Guid ProductId { get; private set; }
    public string ImagePath { get; private set; } = null!;
    public string AltText { get; private set; } = null!;
    public bool IsPrimary { get; private set; }
    public bool IsArchived { get; private set; }
    public int SortOrder { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Product Product { get; private set; } = null!;

    public static ProductImage Create(
        Guid productId,
        string imagePath,
        string? altText,
        bool isPrimary,
        int sortOrder)
    {
        return new ProductImage(
            Guid.NewGuid(),
            productId,
            imagePath,
            altText,
            isPrimary,
            sortOrder);
    }

    public void Update(string imagePath, string? altText, bool isPrimary, int sortOrder)
    {
        ImagePath = imagePath.Trim();
        AltText = (altText ?? string.Empty).Trim();
        IsPrimary = isPrimary;
        SortOrder = sortOrder;
    }

    public Result UpdateProduct(Guid productId)
    {
        if (productId == Guid.Empty)
        {
            return Result.Failure(ProductImageErrors.ProductRequired);
        }

        ProductId = productId;
        return Result.Success();
    }

    public void Archive()
    {
        IsArchived = true;
        IsPrimary = false;
    }

    public void ClearPrimary() => IsPrimary = false;
}
