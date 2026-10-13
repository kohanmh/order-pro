using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCodes;

public sealed record GetAdminOtpCodesQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<OtpCodeAdminItemResponse>>;

public sealed record OtpCodeAdminItemResponse(
    Guid Id,
    string Mobile,
    bool IsUsed,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc);
