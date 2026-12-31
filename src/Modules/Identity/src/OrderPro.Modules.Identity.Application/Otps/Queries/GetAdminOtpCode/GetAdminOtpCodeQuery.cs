using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.Identity.Application.Otps.Queries;

namespace OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCode;

public sealed record GetAdminOtpCodeQuery(Guid Id) : IQuery<OtpCodeAdminResponse>;

public sealed record OtpCodeAdminResponse(
    Guid Id,
    string Mobile,
    bool IsUsed,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc);

internal sealed class GetAdminOtpCodeQueryHandler(IOtpAdminQueryRepository queries)
    : IQueryHandler<GetAdminOtpCodeQuery, OtpCodeAdminResponse>
{
    public async Task<Result<OtpCodeAdminResponse>> Handle(
        GetAdminOtpCodeQuery request,
        CancellationToken cancellationToken)
    {


        OtpCodeAdminResponse? row = await queries.GetByIdAsync(request.Id, cancellationToken);
        return row is null
            ? Result.Failure<OtpCodeAdminResponse>(OtpErrors.NotFound)
            : row;
    }
}
