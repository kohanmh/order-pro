using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;

public sealed record CreateMyStoreCommand(
    Guid UserId,
    Guid CustomerId,
    Guid OperationId,
    string Name,
    string PostalCode,
    string? RoleCode,
    string? Phone,
    string? Fax,
    Guid VerificationId) : ICommand<CreateMyStoreResponse>;