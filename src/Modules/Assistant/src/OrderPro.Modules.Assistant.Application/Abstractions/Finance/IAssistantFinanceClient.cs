using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Finance;

public interface IAssistantFinanceClient
{
    Task<Result<string>> GetWalletAndCreditAsync(
        string bearer,
        Guid customerId,
        CancellationToken cancellationToken);
}
