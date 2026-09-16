using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors;

internal static class VisitorLookup
{
    public static async Task<Result<VisitorProfile>> GetActiveAsync(
        IVisitorProfileRepository repository,
        Guid subjectId,
        CancellationToken cancellationToken)
    {
        VisitorProfile? profile = await repository.GetActiveBySubjectAsync(subjectId, cancellationToken);
        return profile is null
            ? Result.Failure<VisitorProfile>(VisitorErrors.NotActive)
            : profile;
    }
}
