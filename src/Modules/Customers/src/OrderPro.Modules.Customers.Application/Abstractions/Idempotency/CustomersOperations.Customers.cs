using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

internal static partial class CustomersOperations
{
    public static IdempotencyExecution<CustomersWriteModule, Result> AdjustCustomerCredit(AdjustCustomerCreditCommand request) =>
        IdempotencyExecution<CustomersWriteModule>.Receipt(new IdempotencyOperation<CustomersWriteModule>(
            AdjustCustomerCreditName, request.IdempotencyKey,
            BusinessIdempotencyFingerprint.UpgradeUntaggedJson(request.CustomerId,
                BusinessIdempotencyFingerprint.NormalizePreservingNull(Customer.NormalizeCredit(request.TargetBalance)), request.ActorUserId, request.Description.Trim())),
            IdempotencyStorage.ResourceReceipt());

    public static (IdempotencyExecution<CustomersWriteModule, Result<Guid>> Operation, Guid[] CategoryIds) CreateCustomer(CreateCustomerCommand request)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        return (IdempotencyExecution<CustomersWriteModule>.Resource(Mutation(CreateCustomerName, request.IdempotencyKey,
            [
                request.Code?.ToUpperInvariant(), request.Name, request.FirstName, request.LastName,
                request.NationalCode, request.EconomicCode, request.RegistrationNumber, request.Phone, request.Address,
                request.PostalCode, request.OutSourceID, request.OutSourceStatusID, request.OutSourceCompanyID,
                request.CreditLimit, string.Join(',', categoryIds), request.IsActive
            ], actor: request.ActorUserId)), categoryIds);
    }

    public static IdempotencyExecution<CustomersWriteModule, Result<Guid>> RegisterUnverifiedCustomer(RegisterUnverifiedCustomerCommand request, Action? onReplay = null) =>
        IdempotencyExecution<CustomersWriteModule>.Resource(Mutation(RegisterUnverifiedCustomerName, $"user-registered:{request.EventId:D}",
            [request.UserId, request.FirstName, request.LastName], eventId: request.EventId), onReplay);

    public static IdempotencyExecution<CustomersWriteModule, Result> SetCustomerCreditLimit(SetCustomerCreditLimitCommand request) =>
        IdempotencyExecution<CustomersWriteModule>.Receipt(Mutation(SetCustomerCreditLimitName, request.IdempotencyKey,
            [request.CustomerId, request.CreditLimit, request.RowVersion]), IdempotencyStorage.ResourceReceipt(), request.CustomerId);

    public static IdempotencyExecution<CustomersWriteModule, Result> UpdateCustomer(UpdateCustomerCommand request) =>
        IdempotencyExecution<CustomersWriteModule>.Receipt(Mutation(UpdateCustomerName, request.IdempotencyKey,
            [
                request.Id, request.Code, request.Name, request.FirstName, request.LastName, request.NationalCode,
                request.EconomicCode, request.RegistrationNumber, request.Phone, request.Address, request.PostalCode,
                request.OutSourceID, request.OutSourceStatusID, request.OutSourceCompanyID, request.IsActive, request.RowVersion
            ]), IdempotencyStorage.ResourceReceipt(), request.Id);
}
