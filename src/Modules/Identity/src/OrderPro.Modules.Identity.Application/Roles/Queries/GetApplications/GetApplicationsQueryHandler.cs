using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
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
