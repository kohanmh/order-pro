using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.PublicApi;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

internal partial interface IVisitorQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<VisitorListRow> Rows)> GetVisitorProfilesAsync(int page, int pageSize, string? search, bool hasUserMatch, Guid[] matchedUserIds, IReadOnlyList<Guid> matchingBranchIds, Guid? vendorBranchId, bool? isActive, CancellationToken cancellationToken);
}
