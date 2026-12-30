namespace OrderPro.Modules.Customers.Application.Customers.Commands.Import;

public interface ICustomersBulkImportSession
{
    /// <summary>Owns the staged changes of one import chunk and releases them on disposal.</summary>
    IDisposable BeginChunk();

    /// <summary>Wait for other import writers before taking any Serializable range locks.</summary>
    Task AcquireWriteLockAsync(CancellationToken cancellationToken);
}
