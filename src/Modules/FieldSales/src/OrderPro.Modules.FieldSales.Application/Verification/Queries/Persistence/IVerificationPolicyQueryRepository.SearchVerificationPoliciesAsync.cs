using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.FieldSales.Application.Verification.Queries.SearchVerificationPolicies;
using OrderPro.Modules.FieldSales.Application.Verification;
using OrderPro.Modules.FieldSales.Application.Verification.Queries;

namespace OrderPro.Modules.FieldSales.Application.Verification.Queries.Persistence;

internal partial interface IVerificationPolicyQueryRepository : IQueryRepository
{
    Task<List<PolicyRow>> SearchVerificationPoliciesAsync(SearchVerificationPoliciesQuery request, string? search, VerificationPolicySearchCursor? cursor, int take, CancellationToken cancellationToken);
}
