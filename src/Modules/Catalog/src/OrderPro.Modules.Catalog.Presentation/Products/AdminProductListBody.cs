namespace OrderPro.Modules.Catalog.Presentation.Products;

/// <summary>
/// List filters in the JSON body. <see cref="CategoryIds"/> stays off the query
/// string so a large selection does not hit the URL length limit.
/// </summary>
internal sealed class AdminProductListBody
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;

    public string? SearchTerm { get; init; }

    public bool? HasImage { get; init; }

    public Guid? CategoryId { get; init; }

    public Guid? BrandId { get; init; }

    public Guid? TaxRateId { get; init; }

    public bool? IsActive { get; init; }

    public string? Unit { get; init; }

    public IReadOnlyList<Guid>? CategoryIds { get; init; }

    public string? Sku { get; init; }

    public string? Barcode { get; init; }

    public Guid? VendorId { get; init; }

    public string? SortBy { get; init; }

    public string? SortDirection { get; init; }

    public string Search => SearchTerm ?? string.Empty;

    public string? CategoryIdsText =>
        CategoryIds is null || CategoryIds.Count == 0
            ? null
            : string.Join(',', CategoryIds.Where(static id => id != Guid.Empty).Distinct());
}
