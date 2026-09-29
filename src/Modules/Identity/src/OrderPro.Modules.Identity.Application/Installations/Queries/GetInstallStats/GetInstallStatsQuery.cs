using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain.Installations;

namespace OrderPro.Modules.Identity.Application.Installations.Queries.GetInstallStats;

public sealed record GetInstallStatsQuery(Guid UserId) : IQuery<InstallStats>;
