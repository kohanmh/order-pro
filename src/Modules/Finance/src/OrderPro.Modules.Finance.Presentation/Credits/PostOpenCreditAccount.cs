using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Commands.OpenCreditAccount;

namespace OrderPro.Modules.Finance.Presentation.Credits;

internal sealed class PostOpenCreditAccount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/credit-accounts", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CreditOperationResponse> result = await sender.Send(
                new OpenCreditAccountCommand(body.CustomerId, body.LimitMinorUnits, body.IdempotencyKey),
                cancellationToken);
            return result.Match(FinanceHttp.Created, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreditsWrite)
        .Produces<Result<CreditOperationResponse>>(StatusCodes.Status201Created, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Credits);
    }

    internal sealed record Request(Guid CustomerId, long LimitMinorUnits, string IdempotencyKey);
}
