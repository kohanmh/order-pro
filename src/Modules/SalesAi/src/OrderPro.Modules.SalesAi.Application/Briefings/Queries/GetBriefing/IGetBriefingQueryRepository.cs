namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing;

public interface IGetBriefingQueryRepository
{
    Task<GetBriefingRow?> ReadAsync(GetBriefingQuery request, CancellationToken cancellationToken);
}
