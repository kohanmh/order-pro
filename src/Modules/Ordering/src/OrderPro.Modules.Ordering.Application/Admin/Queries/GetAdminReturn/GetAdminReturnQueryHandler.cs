using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturn;

internal sealed class GetAdminReturnQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminReturnQuery, AdminReturnDetailResponse>
{
    public async Task<Result<AdminReturnDetailResponse>> Handle(
        GetAdminReturnQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ReturnRow? value = await repository.GetAdminReturnHeaderAsync(request.ReturnId, cancellationToken);
        if (value is null)
        {
            return Result.Failure<AdminReturnDetailResponse>(ReturnErrors.NotFound(request.ReturnId));
        }

        IReadOnlyList<AdminReturnLineResponse> lines = await repository.GetAdminReturnLinesAsync(request.ReturnId, cancellationToken);

        return new AdminReturnDetailResponse(
            value.Id,
            value.OrderId,
            value.CustomerId,
            OrderingStatusDisplay.ReturnRequest(value.Status),
            value.CreatedAtUtc,
            lines);
    }

    internal sealed record ReturnRow(
        Guid Id,
        Guid OrderId,
        Guid CustomerId,
        string Status,
        DateTime CreatedAtUtc);
}
