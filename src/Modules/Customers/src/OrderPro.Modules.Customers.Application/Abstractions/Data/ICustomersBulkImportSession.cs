namespace OrderPro.Modules.Customers.Application.Abstractions.Data;

public interface ICustomersBulkImportSession
{
    /// <summary>Owns the staged changes of one import chunk and releases them on disposal.</summary>
    IDisposable BeginChunk();
}
