namespace OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

public interface ISalesAiCaller
{
    Task<Guid?> GetAuthorizedVisitorAsync(CancellationToken cancellationToken);
}