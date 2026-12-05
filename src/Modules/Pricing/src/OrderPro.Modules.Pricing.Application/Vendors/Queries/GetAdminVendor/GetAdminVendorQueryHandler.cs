using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Storage;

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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                v.[Id] AS {nameof(VendorDetailRow.Id)},
                v.[Name] AS {nameof(VendorDetailRow.Name)},
                v.[Code] AS {nameof(VendorDetailRow.Code)},
                v.[Phone] AS {nameof(VendorDetailRow.Phone)},
                v.[Address] AS {nameof(VendorDetailRow.Address)},
                v.[EconomicCode] AS {nameof(VendorDetailRow.EconomicCode)},
                v.[ImagePath] AS {nameof(VendorDetailRow.ImagePath)},
                v.[IsActive] AS {nameof(VendorDetailRow.IsActive)}, 
                v.[CreatedAtUtc] AS {nameof(VendorDetailRow.CreatedAtUtc)}, 
                v.[RowVersion] AS {nameof(VendorDetailRow.RowVersion)}
            FROM [pricing].Vendors AS v
            WHERE v.[Id] = @Id;
            """;

        VendorDetailRow? row = await connection.QuerySingleOrDefaultAsync<VendorDetailRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<VendorAdminDetailResponse>(VendorErrors.NotFound(request.Id));
        }

        return new VendorAdminDetailResponse(
            row.Id,
            row.Name,
            row.Code,
            string.IsNullOrEmpty(row.Phone) ? null : row.Phone,
            string.IsNullOrEmpty(row.Address) ? null : row.Address,
            string.IsNullOrEmpty(row.EconomicCode) ? null : row.EconomicCode,
            string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion));
    }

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
