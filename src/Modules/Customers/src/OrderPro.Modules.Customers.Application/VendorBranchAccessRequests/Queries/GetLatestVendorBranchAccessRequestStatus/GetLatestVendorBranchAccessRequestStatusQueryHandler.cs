using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetLatestVendorBranchAccessRequestStatus;

internal sealed class GetLatestVendorBranchAccessRequestStatusQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetLatestVendorBranchAccessRequestStatusQuery, VendorBranchAccessRequestStatus?>
{
    public async Task<Result<VendorBranchAccessRequestStatus?>> Handle(
        GetLatestVendorBranchAccessRequestStatusQuery request,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (1) [Status]
            FROM [customers].[VendorBranchAccessRequests]
            WHERE [StoreId] = @StoreId AND [CustomerId] = @CustomerId AND [VendorId] = @VendorId
            ORDER BY [RequestedAtUtc] DESC, [Id] DESC;
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int? status = await connection.QuerySingleOrDefaultAsync<int?>(
            new CommandDefinition(sql, request, cancellationToken: cancellationToken));

        return Result.Success((VendorBranchAccessRequestStatus?)status);
    }
}
