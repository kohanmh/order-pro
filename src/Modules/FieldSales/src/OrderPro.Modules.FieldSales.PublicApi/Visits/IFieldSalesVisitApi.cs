using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.PublicApi;

public interface IFieldSalesVisitApi
{
    Task<Result<FieldSalesWeeklyPlan>> GetWeeklyPlansAsync(Guid subjectId, CancellationToken cancellationToken);
    Task<Result<FieldSalesVisitCompletion>> CompleteVisitAsync(Guid subjectId, Guid visitId, string outcome,
        string? note, Guid? assistedOrderId, CancellationToken cancellationToken);
}

public sealed record FieldSalesVisitCompletion(Guid Id, bool IsReplay);
