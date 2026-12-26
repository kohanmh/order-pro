
using System.Globalization;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Domain.Roles;
namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetApplications;

internal sealed class GetApplicationsQueryHandler
    : IQueryHandler<GetApplicationsQuery, IReadOnlyList<ApplicationItemResponse>>
{
    public Task<Result<IReadOnlyList<ApplicationItemResponse>>> Handle(
        GetApplicationsQuery request,
        CancellationToken cancellationToken)
    {
        ApplicationItemResponse[] items =
        [
            .. Enum.GetValues<ApplicationType>()
                .OrderBy(type => (int)type)
                .Select(type => new ApplicationItemResponse(
                    (int)type,
                    type.ToString(),
                    DisplayName(type)))
        ];

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length > 0)
        {
            items =
            [
                .. items.Where(item =>
                    item.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.Id.ToString(CultureInfo.InvariantCulture).Contains(term, StringComparison.OrdinalIgnoreCase))
            ];
        }

        return Task.FromResult<Result<IReadOnlyList<ApplicationItemResponse>>>(items);
    }

    private static string DisplayName(ApplicationType type) => type switch
    {
        ApplicationType.Admin => "ادمین",
        ApplicationType.Customer => "مشتری",
        ApplicationType.Visitor => "ویزیتور",
        ApplicationType.Driver => "راننده",
        _ => type.ToString()
    };
}
