using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

internal sealed class GetAdminCategoryQueryHandler(
    ICategoryQueryRepository repository,
    IOrderingMethodsApi ordering,
    IStorageProvider storage)
    : IQueryHandler<GetAdminCategoryQuery, CategoryAdminDetailResponse>
{
    public async Task<Result<CategoryAdminDetailResponse>> Handle(
        GetAdminCategoryQuery request,
        CancellationToken cancellationToken)
    {
        (CategoryRow? row, IReadOnlyList<RestrictionRow> payments, IReadOnlyList<RestrictionRow> deliveries) =
            await repository.LoadAdminCategoryAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<CategoryAdminDetailResponse>(CategoryErrors.NotFound(request.Id));
        }

        Guid[] paymentIds = Methods(payments, nameof(CatalogMethodKind.Payment));
        Guid[] deliveryIds = Methods(deliveries, nameof(CatalogMethodKind.Delivery));

        IReadOnlyDictionary<Guid, string> paymentNames = new Dictionary<Guid, string>();
        IReadOnlyDictionary<Guid, string> deliveryNames = new Dictionary<Guid, string>();
        if (request.CanReadOrderMethodNames)
        {
            Guid[] paymentLookupIds = [.. paymentIds.Where(id => id != Guid.Empty).Distinct()];
            Guid[] deliveryLookupIds = [.. deliveryIds.Where(id => id != Guid.Empty).Distinct()];
            if (paymentLookupIds.Length > 0)
            {
                paymentNames = await ordering.GetPaymentMethodNamesAsync(paymentLookupIds, cancellationToken);
            }

            if (deliveryLookupIds.Length > 0)
            {
                deliveryNames = await ordering.GetDeliveryMethodNamesAsync(deliveryLookupIds, cancellationToken);
            }
        }

        return new CategoryAdminDetailResponse(
            row.Id,
            row.Name,
            row.Slug,
            storage.ToPublicPath(row.ImagePath),
            row.SortOrder,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion),
            MapParent(row.ParentId, row.ParentName, row.GrandparentId, row.GrandparentName),
            MapTax(row.TaxRateId, row.TaxName, row.TaxPercent),
            Named(paymentIds, paymentNames),
            Named(deliveryIds, deliveryNames));
    }

    private static CategoryAdminTaxRef? MapTax(Guid? taxRateId, string? taxName, decimal? taxPercent)
    {
        if (taxRateId is not Guid id || id == Guid.Empty)
        {
            return null;
        }

        return new CategoryAdminTaxRef(id, taxName ?? string.Empty, taxPercent ?? 0m);
    }

    private static CategoryAdminNamedRef? MapParent(
        Guid? parentId,
        string? parentName,
        Guid? grandparentId,
        string? grandparentName)
    {
        if (parentId is not Guid id || id == Guid.Empty)
        {
            return null;
        }

        CategoryAdminNamedRef? grandparent = grandparentId is Guid gpId && gpId != Guid.Empty
            ? new CategoryAdminNamedRef(gpId, grandparentName ?? string.Empty)
            : null;

        return new CategoryAdminNamedRef(id, parentName ?? string.Empty, grandparent);
    }

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, string kind) =>
        [.. restrictions.Where(x => x.Kind == kind).Select(x => x.MethodId)];

    private static CategoryAdminNamedRef[] Named(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        [.. ids.Select(id => new CategoryAdminNamedRef(id, names.GetValueOrDefault(id, string.Empty)))];

    internal sealed record CategoryRow(
        Guid Id,
        string Name,
        string Slug,
        Guid? ParentId,
        string? ParentName,
        Guid? GrandparentId,
        string? GrandparentName,
        string ImagePath,
        int SortOrder,
        Guid? TaxRateId,
        string? TaxName,
        decimal? TaxPercent,
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);

    internal sealed record RestrictionRow(Guid CategoryId, string Kind, Guid MethodId);
}
