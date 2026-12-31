using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Abstractions.Identity;

public interface IFieldSalesVisitorCaller
{
    Task<Result<string>> AuthorizeAsync(Guid subjectId, CancellationToken cancellationToken);
}
