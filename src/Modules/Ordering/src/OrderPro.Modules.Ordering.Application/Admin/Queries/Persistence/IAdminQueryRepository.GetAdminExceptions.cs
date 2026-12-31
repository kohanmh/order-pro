using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<(int totalCount, IReadOnlyList<AdminExceptionResponse> rows)> GetAdminExceptionsAsync(string? search, bool hasStatusMatch, string[] matchedStatuses, int page, int pageSize, CancellationToken cancellationToken);
}
