using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;

internal sealed class GetAdminVendorQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminVendorQuery, VendorAdminDetailResponse>
{
    public async Task<Result<VendorAdminDetailResponse>> Handle(
        GetAdminVendorQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                v.Id, v.Name, v.Code, v.Phone, v.Address, v.EconomicCode,
                v.ImagePath, v.IsActive, v.CreatedAtUtc, v.RowVersion
            FROM [pricing].Vendors AS v
            WHERE v.Id = @Id;
            """;

        VendorDetailRow? row = await connection.QuerySingleOrDefaultAsync<VendorDetailRow>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<VendorAdminDetailResponse>(VendorErrors.NotFound(request.Id));
        }

        return new VendorAdminDetailResponse(
            row.Id,
            row.Name,
            row.Code,
            NullIfEmpty(row.Phone),
            NullIfEmpty(row.Address),
            NullIfEmpty(row.EconomicCode),
            string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion));
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrEmpty(value) ? null : value;

    private sealed record VendorDetailRow(
        Guid Id,
        string Name,
        string Code,
        string Phone,
        string Address,
        string EconomicCode,
        string ImagePath,
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
