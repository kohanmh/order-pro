using System.Globalization;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.Identity.Application.Permissions.Queries;

namespace OrderPro.Modules.Identity.Application.Permissions.Queries.All;

internal sealed class GetPermissionsGroupedQueryHandler(IPermissionQueryRepository queries)
    : IQueryHandler<GetPermissionsGroupedQuery, List<PermissionModuleResponse>>
{
    public async Task<Result<List<PermissionModuleResponse>>> Handle(
        GetPermissionsGroupedQuery request,
        CancellationToken cancellationToken)
    {


        var permissions = (await queries.GetAllAsync(cancellationToken)).ToList();

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length > 0)
        {
            permissions = permissions
                .Where(item =>
                    item.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.DisplayNameFa.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.Resource.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.ResourceFa.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.Id.ToString(CultureInfo.InvariantCulture).Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        List<PermissionModuleResponse> result =
        [
            .. permissions
                .GroupBy(item => (item.Application, item.Resource))
                .Select(group => new PermissionModuleResponse(
                    group.Key.Resource,
                    group.Select(item => item.ResourceFa)
                        .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? string.Empty,
                    group.Key.Application,
                    [.. group.Select(item => new PermissionItemResponse(
                        item.Id,
                        item.Name,
                        item.DisplayNameFa))]))
        ];

        return result;
    }

}

internal sealed record PermissionQueryItem(
    int Id,
    string Name,
    string DisplayNameFa,
    string Resource,
    string ResourceFa,
    int Application);
