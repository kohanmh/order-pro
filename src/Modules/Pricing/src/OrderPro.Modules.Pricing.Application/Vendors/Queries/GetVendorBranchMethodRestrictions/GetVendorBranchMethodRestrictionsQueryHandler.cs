using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorBranchMethodRestrictions;

internal sealed class GetVendorBranchMethodRestrictionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVendorBranchMethodRestrictionsQuery, VendorBranchMethodRestrictionsResponse>
{
    public async Task<Result<VendorBranchMethodRestrictionsResponse>> Handle(
        GetVendorBranchMethodRestrictionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.VendorBranchId == Guid.Empty)
        {
            return Result.Failure<VendorBranchMethodRestrictionsResponse>(
                VendorBranchErrors.NotFound(request.VendorBranchId));
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT b.Id
            FROM [pricing].VendorBranches AS b
            WHERE b.Id = @VendorBranchId;

            SELECT Kind, MethodId
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE VendorBranchId = @VendorBranchId;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            sql,
            new { request.VendorBranchId });
        BranchRow? branch = await grid.ReadSingleOrDefaultAsync<BranchRow>();
        List<RestrictionRow> restrictions = (await grid.ReadAsync<RestrictionRow>()).AsList();
        if (branch is null)
        {
            return Result.Failure<VendorBranchMethodRestrictionsResponse>(
                VendorBranchErrors.NotFound(request.VendorBranchId));
        }

        Guid[] payments = Methods(restrictions, nameof(BranchMethodKind.Payment));
        Guid[] deliveries = Methods(restrictions, nameof(BranchMethodKind.Delivery));
        return new VendorBranchMethodRestrictionsResponse(
            request.VendorBranchId,
            payments.Length == 0 ? null : payments,
            deliveries.Length == 0 ? null : deliveries);
    }

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, string kind) =>
        [.. restrictions.Where(x => x.Kind == kind).Select(x => x.MethodId).OrderBy(x => x)];

    private sealed record BranchRow(Guid Id);

    private sealed record RestrictionRow(string Kind, Guid MethodId);
}
