namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;

public interface IGetVisitQueryRepository
{
    Task<GetVisitRow?> ReadAsync(GetVisitQuery request, CancellationToken cancellationToken);
}
