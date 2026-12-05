using OrderPro.Modules.Customers.Domain.Customers;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;

internal sealed class GetCustomerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerQuery, CustomerResponse>
{
    public async Task<Result<CustomerResponse>> Handle(GetCustomerQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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
                c.OutSourceID,
                c.OutSourceStatusID,
                c.OutSourceCompanyID,
                c.CreditLimit,
                c.CurrentCredit,
                c.IsActive,
                c.CreatedAt,
                c.RowVersion
            FROM [customers].Customers AS c
            WHERE c.Id = @CustomerId;
            """;

        CustomerRow? row = await connection.QuerySingleOrDefaultAsync<CustomerRow>(new CommandDefinition(
            sql,
            new { request.CustomerId }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<CustomerResponse>(CustomerErrors.NotFound(request.CustomerId));
        }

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
            row.OutSourceID,
            row.OutSourceStatusID,
            row.OutSourceCompanyID,
            row.CreditLimit,
            row.CurrentCredit,
            row.CreditLimit - row.CurrentCredit,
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
        string OutSourceID,
        string OutSourceStatusID,
        int? OutSourceCompanyID,
        decimal CreditLimit,
        decimal CurrentCredit,
        bool IsActive,
        DateTime CreatedAt,
        byte[] RowVersion);
}
