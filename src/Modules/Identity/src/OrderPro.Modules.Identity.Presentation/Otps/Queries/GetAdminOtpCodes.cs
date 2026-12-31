using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCodes;

namespace OrderPro.Modules.Identity.Presentation.Otps;

internal sealed class GetAdminOtpCodes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("otp-codes", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<OtpCodeAdminItemResponse>> result = await sender.Send(
                new GetAdminOtpCodesQuery(page, pageSize, searchTerm ?? ""),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<OtpCodeAdminItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
