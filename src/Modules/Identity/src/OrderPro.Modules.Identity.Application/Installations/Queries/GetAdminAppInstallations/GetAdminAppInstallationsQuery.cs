using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Installations.Queries.GetAdminAppInstallations;

public sealed record GetAdminAppInstallationsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<AppInstallationAdminItemResponse>>;

public sealed record AppInstallationAdminItemResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string DeviceId,
    string Platform,
    bool IsActive,
    DateTime InstalledAtUtc,
    DateTime LastSeenUtc);
