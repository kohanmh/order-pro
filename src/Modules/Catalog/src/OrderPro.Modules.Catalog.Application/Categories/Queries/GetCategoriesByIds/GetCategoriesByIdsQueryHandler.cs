using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;

internal sealed class GetCategoriesByIdsQueryHandler(ICategoryQueryRepository repository)
    : IQueryHandler<GetCategoriesByIdsQuery, IReadOnlyList<CategoryLookupResponse>>
{
    public async Task<Result<IReadOnlyList<CategoryLookupResponse>>> Handle(
        GetCategoriesByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<CategoryLookupResponse>();
        }

        List<CategoryLookupRow> rows = await repository.GetCategoriesByIdsAsync(ids, cancellationToken);

        var byId = rows.ToDictionary(
            row => row.Id,
            row => new CategoryLookupResponse(
                row.Id,
                row.Name,
                MapParent(row.ParentId, row.ParentName, row.GrandparentId, row.GrandparentName)));

        return ids
            .Select(id => byId.TryGetValue(id, out CategoryLookupResponse? item)
                ? item
                : new CategoryLookupResponse(id, string.Empty, null))
            .ToArray();
    }

    private static CategoryParentLookupResponse? MapParent(
        Guid? parentId,
        string? parentName,
        Guid? grandparentId,
        string? grandparentName)
    {
        if (parentId is not Guid id || id == Guid.Empty)
        {
            return null;
        }

        CategoryParentLookupResponse? grandparent =
            grandparentId is Guid gp && gp != Guid.Empty
                ? new CategoryParentLookupResponse(gp, grandparentName ?? string.Empty)
                : null;

        return new CategoryParentLookupResponse(id, parentName ?? string.Empty, grandparent);
    }

    internal sealed record CategoryLookupRow(
        Guid Id,
        string Name,
        Guid? ParentId,
        string? ParentName,
        Guid? GrandparentId,
        string? GrandparentName);
}
