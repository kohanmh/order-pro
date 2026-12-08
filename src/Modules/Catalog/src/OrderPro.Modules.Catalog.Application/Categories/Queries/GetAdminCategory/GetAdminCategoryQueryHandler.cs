using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Abstractions.Ordering;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

internal sealed class GetAdminCategoryQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IOrderMethodLookupClient orderMethodLookup,
    IStorageProvider storage)
    : IQueryHandler<GetAdminCategoryQuery, CategoryAdminDetailResponse>
{
    public async Task<Result<CategoryAdminDetailResponse>> Handle(
        GetAdminCategoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                c.[Id] AS {nameof(CategoryRow.Id)},
                c.[Name] AS {nameof(CategoryRow.Name)},
                c.[Slug] AS {nameof(CategoryRow.Slug)},
                CASE
                    WHEN c.[ParentId] IS NULL
                        OR c.[ParentId] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE c.[ParentId]
                END AS {nameof(CategoryRow.ParentId)},
                p.[Name] AS {nameof(CategoryRow.ParentName)},
                CASE
                    WHEN p.[ParentId] IS NULL
                        OR p.[ParentId] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE p.[ParentId]
                END AS {nameof(CategoryRow.GrandparentId)},
                gp.[Name] AS {nameof(CategoryRow.GrandparentName)},
                c.[ImagePath] AS {nameof(CategoryRow.ImagePath)},
                c.[SortOrder] AS {nameof(CategoryRow.SortOrder)},
                c.[TaxRateId] AS {nameof(CategoryRow.TaxRateId)},
                t.[Name] AS {nameof(CategoryRow.TaxName)},
                t.[Percent] AS {nameof(CategoryRow.TaxPercent)},
                c.[IsActive] AS {nameof(CategoryRow.IsActive)},
                c.[CreatedAtUtc] AS {nameof(CategoryRow.CreatedAtUtc)},
                c.[RowVersion] AS {nameof(CategoryRow.RowVersion)}
            FROM [catalog].Categories AS c
            LEFT JOIN [catalog].Categories AS p ON p.[Id] = c.[ParentId]
            LEFT JOIN [catalog].Categories AS gp ON gp.[Id] = p.[ParentId]
            LEFT JOIN [catalog].TaxRates AS t ON t.[Id] = c.[TaxRateId]
            WHERE c.[Id] = @Id;

            SELECT 
                [CategoryId], 
                [Kind], 
                [MethodId]
            FROM [catalog].CategoryMethodRestrictions
            WHERE [CategoryId] = @Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        CategoryRow? row = await grid.ReadSingleOrDefaultAsync<CategoryRow>();
        List<RestrictionRow> restrictions = (await grid.ReadAsync<RestrictionRow>()).AsList();
        if (row is null)
        {
            return Result.Failure<CategoryAdminDetailResponse>(CategoryErrors.NotFound(request.Id));
        }

        Guid[] paymentIds = Methods(restrictions, nameof(CatalogMethodKind.Payment));
        Guid[] deliveryIds = Methods(restrictions, nameof(CatalogMethodKind.Delivery));

        Task<IReadOnlyDictionary<Guid, string>> paymentNamesTask =
            orderMethodLookup.GetPaymentMethodNamesAsync(paymentIds, cancellationToken);

        Task<IReadOnlyDictionary<Guid, string>> deliveryNamesTask =
            orderMethodLookup.GetDeliveryMethodNamesAsync(deliveryIds, cancellationToken);

        await Task.WhenAll(paymentNamesTask, deliveryNamesTask);

        IReadOnlyDictionary<Guid, string> paymentNames = await paymentNamesTask;
        IReadOnlyDictionary<Guid, string> deliveryNames = await deliveryNamesTask;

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

    private sealed record CategoryRow(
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

    private sealed record RestrictionRow(Guid CategoryId, string Kind, Guid MethodId);
}
