using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class GetAdminWallets : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/wallets", async (
            [AsParameters] GetAdminWalletsRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<WalletAdminResponse>> result = await sender.Send(
                new GetWalletsQuery(
                    Page: request.Page,
                    PageSize: request.PageSize ?? 10,
                    SearchTerm: request.SearchTerm ?? string.Empty,
                    CustomerId: request.CustomerId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<PaginatedResult<WalletAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }
}

internal sealed class GetAdminWalletsRequest
{
    public int Page { get; init; } = 1;
    public int? PageSize { get; init; } = 10;
    public string? SearchTerm { get; init; }
    public Guid? CustomerId { get; init; }
}
