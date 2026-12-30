using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

internal sealed class CustomersIdempotencyPolicy : IIdempotencyPolicy<CustomersWriteModule>
{
    internal const string ModuleScope = "module";

    public Error KeyRequired => CustomerErrors.IdempotencyKeyRequired;

    public Error Conflict(string operationName) => operationName == CustomersOperations.AdjustCustomerCreditName
        ? CustomerErrors.CreditIdempotencyConflict : CustomerErrors.IdempotencyConflict;

    public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(operationName, ModuleScope, key);

}
