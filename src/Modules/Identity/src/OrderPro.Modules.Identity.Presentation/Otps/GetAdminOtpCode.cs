using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCode;

namespace OrderPro.Modules.Identity.Presentation.Otps;

internal sealed class GetAdminOtpCode : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("otp-codes/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<OtpCodeAdminResponse> result =
                await sender.Send(new GetAdminOtpCodeQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<OtpCodeAdminResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
