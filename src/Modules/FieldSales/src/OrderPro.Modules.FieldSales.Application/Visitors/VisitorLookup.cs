using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visitors;

internal static class VisitorLookup
{
    public static async Task<Result<Visitor>> GetActiveAsync(
        IVisitorProfileCommandRepository repository,
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        Visitor? profile = await repository.GetActiveBySubjectAsync(subjectId, cancellationToken);
        return profile is null
            ? Result.Failure<Visitor>(VisitorErrors.NotActive)
            : profile;
    }

    public static async Task<Result<VisitorScopeRow>> GetActiveAsync(
        IVisitorQueryRepository repository,
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        VisitorScopeRow? profile = await repository.FindSubjectAsync(subjectId, true, cancellationToken);
        return profile is null
            ? Result.Failure<VisitorScopeRow>(VisitorErrors.NotActive)
            : profile;
    }
}
