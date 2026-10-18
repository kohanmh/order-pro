using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Http;

public interface IAssistantHttpGateway
{
    Task<Result<string>> SendAsync(
        string clientName,
        string method,
        string path,
        string bearer,
        string? jsonBody,
        CancellationToken cancellationToken);
}
