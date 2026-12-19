namespace OrderPro.BuildingBlocks.Application.Data;

/// <summary>Persists the changes staged by a command in its owning module.</summary>
public interface ICommandUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
