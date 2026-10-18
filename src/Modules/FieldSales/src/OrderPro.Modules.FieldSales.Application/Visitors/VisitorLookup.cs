using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visitors;

internal static class VisitorLookup
{
    public static async Task<Result<Visitor>> GetActiveAsync(
        IVisitorProfileRepository repository,
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        Visitor? profile = await repository.GetActiveBySubjectAsync(subjectId, cancellationToken);
        return profile is null
            ? Result.Failure<Visitor>(VisitorErrors.NotActive)
            : profile;
    }
}
