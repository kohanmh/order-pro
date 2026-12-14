using OrderPro.Modules.Customers.Application.Stores;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;

internal sealed class GetStoreQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStoreQuery, StoreResponse>
{
    public async Task<Result<StoreResponse>> Handle(GetStoreQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                s.Id,
                s.CustomerId,
                c.Name AS CustomerName,
                s.Name,
                s.Code,
                s.Phone,
                s.Fax,
                s.Address,
                s.PostalCode,
                s.Latitude,
                s.Longitude,
                s.TagCode,
                s.NfcTagGuid AS NfcTagUid,
                s.VisitQrCode,
                s.Description,
                s.DiscountPercent,
                s.IsActive,
                s.CreatedAt,
                s.RowVersion,
                s.InitialCoverage
                city.Id AS CityId,
                city.Name AS CityName
            FROM [customers].Stores AS s
            LEFT JOIN [customers].Customers AS c ON s.CustomerId = c.Id
            LEFT JOIN [customers].Cities AS city ON s.CityId = city.Id
            WHERE s.Id = @StoreId;

            SELECT
                sc.Id,
                sc.Name
            FROM [customers].StoreCategoryMemberships AS scm
            INNER JOIN [customers].StoreCategories AS sc ON sc.Id = scm.CategoryId
            WHERE scm.StoreId = @StoreId
            ORDER BY sc.Name;

            SELECT
                r.Scope,
                r.ScopeId,
                r.Kind,
                r.MethodId
            FROM [customers].StoreMethodRestrictions AS r
            WHERE (r.Scope = N'Store' AND r.ScopeId = @StoreId)
               OR (r.Scope = N'StoreCategory' AND r.ScopeId IN (
                    SELECT scm.CategoryId
                    FROM [customers].StoreCategoryMemberships AS scm
                    WHERE scm.StoreId = @StoreId));
            """;

        await using SqlMapper.GridReader grid =
            await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.StoreId }, cancellationToken: cancellationToken));

        StoreRow? store = await grid.ReadSingleOrDefaultAsync<StoreRow>();
        if (store is null)
        {
            return Result.Failure<StoreResponse>(StoreErrors.NotFound(request.StoreId));
        }

        List<StoreAssignedCategoryResponse> categories =
            (await grid.ReadAsync<StoreAssignedCategoryResponse>()).AsList();
        List<Guid> categoryIds = [.. categories.Select(x => x.Id)];
        List<RestrictionRow> restrictions = (await grid.ReadAsync<RestrictionRow>()).AsList();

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
        IReadOnlyList<RestrictionRow> rows,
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

    private sealed record StoreRow(
        Guid Id,
        Guid CustomerId,
        string? CustomerName,
        string Name,
        string Code,
        string Phone,
        string? Fax,
        string Address,
        string PostalCode,
        decimal? Latitude,
        decimal? Longitude,
        string TagCode,
        string NfcTagUid,
        string VisitQrCode,
        string Description,
        decimal DiscountPercent,
        bool IsActive,
        DateTime CreatedAt,
        byte[] RowVersion,
        int? CityId,
        string? CityName,
        string? InitialCoverage);

    private sealed record RestrictionRow(
        StoreMethodScope Scope,
        Guid ScopeId,
        StoreMethodKind Kind,
        Guid MethodId);
}
