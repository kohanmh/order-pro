using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

internal sealed class CustomersIdempotencyPolicy : IIdempotencyPolicy<CustomersWriteModule>
{
    private const string Scope = "module";

    public Error KeyRequired => CustomerErrors.IdempotencyKeyRequired;

    public Error Conflict(string operationName) => operationName == CustomersOperations.AdjustCustomerCredit
        ? CustomerErrors.CreditIdempotencyConflict : CustomerErrors.IdempotencyConflict;

    public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(operationName, Scope, key);

}
