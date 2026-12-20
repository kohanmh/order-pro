using OrderPro.Modules.Customers.Application.Stores.Coverage;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;

internal sealed class GetStoreQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetStoreQuery, StoreResponse>
{
    public async Task<Result<StoreResponse>> Handle(GetStoreQuery request, CancellationToken cancellationToken)
    {

        (StoreDetailRow? store, IReadOnlyList<StoreAssignedCategoryResponse> categories, IReadOnlyList<StoreMethodRestrictionRow> restrictions) =
            await repository.GetStoreAsync(request.StoreId, cancellationToken);
        if (store is null)
        {
            return Result.Failure<StoreResponse>(StoreErrors.NotFound(request.StoreId));
        }

        List<Guid> categoryIds = [.. categories.Select(category => category.Id)];

        StoreCityResponse? city = store.CityId is null
            ? null
            : new StoreCityResponse(store.CityId.Value, store.CityName ?? string.Empty);

        return new StoreResponse(
            store.Id,
            new StoreCustomerResponse(store.CustomerId, store.CustomerName ?? string.Empty),
            store.Name,
            store.Code,
            store.Phone,
            store.Fax ?? string.Empty,
            store.Address,
            store.PostalCode,
            store.Latitude,
            store.Longitude,
            city,
            store.TagCode,
            store.NfcTagUid,
            store.VisitQrCode,
            store.Description,
            store.DiscountPercent,
            categoryIds,
            categories,
            Resolve(restrictions, store.Id, categoryIds, StoreMethodKind.Payment),
            Resolve(restrictions, store.Id, categoryIds, StoreMethodKind.Delivery),
            store.IsActive,
            store.CreatedAt,
            Convert.ToBase64String(store.RowVersion),
            StoreCoverage.Read(store.InitialCoverage));
    }

    private static Guid[] Resolve(
        IReadOnlyList<StoreMethodRestrictionRow> rows,
        Guid storeId,
        List<Guid> categories,
        StoreMethodKind kind)
    {
        var direct = rows
            .Where(x => x.Scope == StoreMethodScope.Store && x.ScopeId == storeId && x.Kind == kind)
            .Select(x => x.MethodId)
            .ToHashSet();

        HashSet<Guid>? groups = null;
        if (categories.Count > 0)
        {
            groups = [];
            foreach (Guid category in categories)
            {
                Guid[] categoryMethods = rows
                    .Where(x => x.Scope == StoreMethodScope.StoreCategory && x.ScopeId == category && x.Kind == kind)
                    .Select(x => x.MethodId)
                    .ToArray();

                if (categoryMethods.Length == 0)
                {
                    groups = null;
                    break;
                }

                groups.UnionWith(categoryMethods);
            }
        }

        if (direct.Count == 0 && groups is null)
        {
            return [];
        }

        if (direct.Count == 0)
        {
            return groups!.Order().ToArray();
        }

        if (groups is null)
        {
            return direct.Order().ToArray();
        }

        return direct.Intersect(groups).Order().ToArray();
    }
}
