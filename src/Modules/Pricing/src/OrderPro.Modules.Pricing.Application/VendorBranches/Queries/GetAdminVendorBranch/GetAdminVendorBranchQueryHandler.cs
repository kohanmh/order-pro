using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Application.Abstractions.Ordering;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranch;

internal sealed class GetAdminVendorBranchQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IOrderMethodLookupClient orderMethodLookup)
    : IQueryHandler<GetAdminVendorBranchQuery, VendorBranchAdminResponse>
{
    public async Task<Result<VendorBranchAdminResponse>> Handle(
        GetAdminVendorBranchQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                b.[Id] AS {nameof(BranchRow.Id)},
                b.[VendorId] AS {nameof(BranchRow.VendorId)},
                b.[Name] AS {nameof(BranchRow.Name)},
                b.[Code] AS {nameof(BranchRow.Code)},
                b.[Phone] AS {nameof(BranchRow.Phone)},
                b.[Address] AS {nameof(BranchRow.Address)},
                b.[IsActive] AS {nameof(BranchRow.IsActive)},
                b.[RowVersion] AS {nameof(BranchRow.RowVersion)},
                v.[Name] AS {nameof(BranchRow.VendorName)}
            FROM [pricing].VendorBranches AS b
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE b.Id = @Id;

            SELECT
                VendorBranchId AS {nameof(RestrictionRow.VendorBranchId)},
                Kind AS {nameof(RestrictionRow.Kind)},
                MethodId AS {nameof(RestrictionRow.MethodId)}
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE VendorBranchId = @Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        BranchRow? vendorBranch = await grid.ReadSingleOrDefaultAsync<BranchRow>();
        if (vendorBranch is null)
        {
            return Result.Failure<VendorBranchAdminResponse>(VendorBranchErrors.NotFound(request.Id));
        }

        List<RestrictionRow> restrictions = (await grid.ReadAsync<RestrictionRow>()).AsList();

        Guid[] paymentIds =
        [
            .. restrictions
                .Where(x => x.Kind == nameof(BranchMethodKind.Payment))
                .Select(x => x.MethodId)
        ];
        Guid[] deliveryIds =
        [
            .. restrictions
                .Where(x => x.Kind == nameof(BranchMethodKind.Delivery))
                .Select(x => x.MethodId)
        ];

        Task<IReadOnlyDictionary<Guid, string>> paymentNamesTask =
            orderMethodLookup.GetPaymentMethodNamesAsync(paymentIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> deliveryNamesTask =
            orderMethodLookup.GetDeliveryMethodNamesAsync(deliveryIds, cancellationToken);
        await Task.WhenAll(paymentNamesTask, deliveryNamesTask);

        return VendorBranchAdminMapping.ToResponse(
            vendorBranch,
            restrictions,
            await paymentNamesTask,
            await deliveryNamesTask);
    }
}
