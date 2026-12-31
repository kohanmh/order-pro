using OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCodes;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCode;
using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.Application.Otps.Queries;

internal interface IOtpAdminQueryRepository : IQueryRepository
{
    Task<OtpCodeAdminResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<OtpCodeAdminItemResponse> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken);
}
