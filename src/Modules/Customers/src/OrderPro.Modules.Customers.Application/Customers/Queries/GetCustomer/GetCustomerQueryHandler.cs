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
            $"""
             SELECT
                 Id AS {nameof(CustomerResponse.Id)},
                 Code AS {nameof(CustomerResponse.Code)},
                 Name AS {nameof(CustomerResponse.Name)},
                 FirstName AS {nameof(CustomerResponse.FirstName)},
                 LastName AS {nameof(CustomerResponse.LastName)},
                 NationalCode AS {nameof(CustomerResponse.NationalCode)},
                 EconomicCode AS {nameof(CustomerResponse.EconomicCode)},
                 RegistrationNumber AS {nameof(CustomerResponse.RegistrationNumber)},
                 Phone AS {nameof(CustomerResponse.Phone)},
                 Address AS {nameof(CustomerResponse.Address)},
                 PostalCode AS {nameof(CustomerResponse.PostalCode)},
                 CreditLimit AS {nameof(CustomerResponse.CreditLimit)},
                 CurrentCredit AS {nameof(CustomerResponse.CurrentCredit)},
                 IsActive AS {nameof(CustomerResponse.IsActive)},
                 CreatedAt AS {nameof(CustomerResponse.CreatedAt)},
                 UpdatedAt AS {nameof(CustomerResponse.UpdatedAt)}
             FROM [customers].Customers
             WHERE Id = @CustomerId
             """;

        CustomerResponse? customer = await connection.QuerySingleOrDefaultAsync<CustomerResponse>(sql, request);

        if (customer is null)
        {
            return Result.Failure<CustomerResponse>(CustomerErrors.NotFound(request.CustomerId));
        }

        return customer;
    }
}
