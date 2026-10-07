using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Installations;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Installations.Queries.GetInstallStats;

internal sealed class GetInstallStatsQueryHandler(IUserRepository users, IAppInstallationRepository installations)
    : IQueryHandler<GetInstallStatsQuery, InstallStats>
{
    public static readonly Error Forbidden =
        Error.Problem("Installations.Forbidden", "Access denied");

    public async Task<Result<InstallStats>> Handle(GetInstallStatsQuery request, CancellationToken cancellationToken)
    {
        User? user = await users.GetAsync(request.UserId, cancellationToken);
        if (user is null || !user.IsAdmin && !user.IsSuperuser)
        {
            return Result.Failure<InstallStats>(Forbidden);
        }

        return Result.Success(await installations.GetStatsAsync(cancellationToken));
    }
}
