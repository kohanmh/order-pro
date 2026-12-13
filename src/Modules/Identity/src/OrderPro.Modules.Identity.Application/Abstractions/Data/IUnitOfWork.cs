namespace OrderPro.Modules.Identity.Application.Abstractions.Data;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<Result> ExecuteRegistrationAsync(Func<CancellationToken, Task<Result>> action, CancellationToken cancellationToken);
}
