using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Ordering;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranch;

internal sealed class GetAdminVendorBranchQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IOrderMethodLookupClient orderMethodLookup)
    : IQueryHandler<GetAdminVendorBranchQuery, VendorBranchAdminResponse>
{
    public async Task<Result<VendorBranchAdminResponse>> Handle(
        GetAdminVendorBranchQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                b.Id, b.VendorId, b.Name, b.Code, b.Phone, b.Address, b.IsActive, b.RowVersion,
                v.Name AS VendorName
            FROM [pricing].VendorBranches AS b
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE b.Id = @Id;

            SELECT VendorBranchId, Kind, MethodId
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE VendorBranchId = @Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(sql, new { request.Id });
        BranchRow? row = await grid.ReadSingleOrDefaultAsync<BranchRow>();
        List<RestrictionRow> restrictions = (await grid.ReadAsync<RestrictionRow>()).AsList();
        if (row is null)
        {
            return Result.Failure<VendorBranchAdminResponse>(VendorBranchErrors.NotFound(request.Id));
        }

        Guid[] paymentIds = [.. restrictions
            .Where(x => x.Kind == nameof(BranchMethodKind.Payment))
            .Select(x => x.MethodId)];
        Guid[] deliveryIds = [.. restrictions
            .Where(x => x.Kind == nameof(BranchMethodKind.Delivery))
            .Select(x => x.MethodId)];

        Task<IReadOnlyDictionary<Guid, string>> paymentNamesTask =
            orderMethodLookup.GetPaymentMethodNamesAsync(paymentIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> deliveryNamesTask =
            orderMethodLookup.GetDeliveryMethodNamesAsync(deliveryIds, cancellationToken);
        await Task.WhenAll(paymentNamesTask, deliveryNamesTask);

        return VendorBranchAdminMapping.ToResponse(
            row,
            restrictions,
            await paymentNamesTask,
            await deliveryNamesTask);
    }
}
