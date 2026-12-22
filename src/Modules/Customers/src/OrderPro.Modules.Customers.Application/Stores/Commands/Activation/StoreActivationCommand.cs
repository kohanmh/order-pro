namespace OrderPro.Modules.Customers.Application.Stores.Commands.Activation;

public sealed record StoreActivationCommand(
    Guid StoreId,
    bool IsActive) : ICommand;