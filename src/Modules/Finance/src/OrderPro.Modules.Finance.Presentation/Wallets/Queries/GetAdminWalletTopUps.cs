using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class GetAdminWalletTopUps : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/wallet-topups", async (
            string? status,
            int? page,
            int? pageSize,
            string? searchTerm,
            DateTime? createdFromUtc,
            DateTime? createdToUtc,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<WalletTopUpResponse>> result = await sender.Send(
                new GetWalletTopUpsQuery(status, page ?? 1, pageSize ?? 20, searchTerm ?? string.Empty, createdFromUtc, createdToUtc),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<PaginatedResult<WalletTopUpResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }
}
