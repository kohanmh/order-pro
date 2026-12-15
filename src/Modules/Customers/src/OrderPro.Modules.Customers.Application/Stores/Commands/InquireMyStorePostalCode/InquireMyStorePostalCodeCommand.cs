using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;

public sealed record InquireMyStorePostalCodeCommand(Guid UserId, Guid CustomerId, string PostalCode)
    : ICommand<InquireMyStorePostalCodeResponse>;