using OrderPro.Modules.Catalog.Domain.Categories;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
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
            """
            SELECT
                c.[Id],
                c.[Name],
                c.[Slug],
                CASE
                    WHEN c.[ParentId] IS NULL
                        OR c.[ParentId] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE c.[ParentId]
                END AS ParentId,
                p.[Name] AS ParentName,
                CASE
                    WHEN p.[ParentId] IS NULL
                        OR p.[ParentId] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE p.[ParentId]
                END AS GrandparentId,
                gp.[Name] AS GrandparentName,
                c.[ImagePath],
                c.[SortOrder],
                c.[TaxRateId],
                c.[IsActive],
                c.[CreatedAtUtc],
                c.[RowVersion]
            FROM [catalog].Categories AS c
            LEFT JOIN [catalog].Categories AS p ON p.Id = c.ParentId
            LEFT JOIN [catalog].Categories AS gp ON gp.Id = p.ParentId
            WHERE c.Id = @Id;

            SELECT [CategoryId], [Kind], [MethodId]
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
            row.TaxRateId,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion),
            Named(paymentIds, paymentNames),
            Named(deliveryIds, deliveryNames),
            MapParent(row.ParentId, row.ParentName, row.GrandparentId, row.GrandparentName));
    }

    private static CategoryAdminParentRef? MapParent(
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

        return new CategoryAdminParentRef(id, parentName ?? string.Empty, grandparent);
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
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);

    private sealed record RestrictionRow(Guid CategoryId, string Kind, Guid MethodId);
}
