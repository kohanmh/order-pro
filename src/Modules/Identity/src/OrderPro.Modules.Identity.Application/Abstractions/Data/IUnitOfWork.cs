namespace OrderPro.Modules.Identity.Application.Abstractions.Data;

public interface IUnitOfWork : OrderPro.BuildingBlocks.Application.Data.ICommandUnitOfWork
{
    Task<Result> ExecuteRegistrationAsync(Func<CancellationToken, Task<Result>> action, CancellationToken cancellationToken);
}
