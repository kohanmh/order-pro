using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;

public sealed record CreateMyStoreCommand(Guid UserId, Guid CustomerId, Guid OperationId, string Name, int CityId,
    string Address, string PostalCode, decimal? Longitude, decimal? Latitude) : ICommand<CreateMyStoreResponse>;
