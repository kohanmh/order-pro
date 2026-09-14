using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;

internal sealed class GetCustomerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerQuery, CustomerResponse>
{
    public async Task<Result<CustomerResponse>> Handle(GetCustomerQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                c.Id,
                c.Code,
                c.Name,
                c.FirstName,
                c.LastName,
                c.NationalCode,
                c.EconomicCode,
                c.RegistrationNumber,
                c.Phone,
                c.Address,
                c.PostalCode,
                c.CreditLimit,
                c.CurrentCredit,
                c.IsActive,
                c.CreatedAt,
                c.RowVersion
            FROM [customers].Customers AS c
            WHERE c.Id = @CustomerId;

            SELECT ccm.CategoryId
            FROM [customers].CustomerCategoryMemberships AS ccm
            WHERE ccm.CustomerId = @CustomerId
            ORDER BY ccm.CategoryId;

            SELECT COUNT(*)
            FROM [customers].Stores AS s
            WHERE s.CustomerId = @CustomerId;
            """;

        await using SqlMapper.GridReader grid =
            await connection.QueryMultipleAsync(sql, new { request.CustomerId });

        CustomerRow? row = await grid.ReadSingleOrDefaultAsync<CustomerRow>();
        if (row is null)
        {
            return Result.Failure<CustomerResponse>(CustomerErrors.NotFound(request.CustomerId));
        }

        List<Guid> categoryIds = (await grid.ReadAsync<Guid>()).AsList();
        int storeCount = await grid.ReadSingleAsync<int>();

        return new CustomerResponse(
            row.Id,
            row.Code,
            row.Name,
            row.FirstName,
            row.LastName,
            row.NationalCode,
            row.EconomicCode,
            row.RegistrationNumber,
            row.Phone,
            row.Address,
            row.PostalCode,
            row.CreditLimit,
            row.CurrentCredit,
            row.CreditLimit - row.CurrentCredit,
            categoryIds,
            storeCount,
            row.IsActive,
            row.CreatedAt,
            Convert.ToBase64String(row.RowVersion));
    }

    private sealed record CustomerRow(
        Guid Id,
        string Code,
        string Name,
        string FirstName,
        string LastName,
        string NationalCode,
        string EconomicCode,
        string RegistrationNumber,
        string Phone,
        string Address,
        string PostalCode,
        decimal CreditLimit,
        decimal CurrentCredit,
        bool IsActive,
        DateTime CreatedAt,
        byte[] RowVersion);
}
