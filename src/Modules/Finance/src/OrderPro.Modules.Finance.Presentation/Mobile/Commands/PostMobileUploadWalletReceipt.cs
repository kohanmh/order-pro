using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Wallets.Commands.UploadWalletReceipt;

namespace OrderPro.Modules.Finance.Presentation.Mobile;

internal sealed class PostMobileUploadWalletReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/portal/wallet/receipts", async (
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!httpContext.Request.HasFormContentType)
            {
                return Results.BadRequest();
            }

            IFormCollection form = await httpContext.Request.ReadFormAsync(cancellationToken);
            IFormFile? file = form.Files.GetFile("file");
            if (file is null)
            {
                return Results.BadRequest();
            }

            if (file.Length > WalletTopUpInputPolicy.MaxReceiptFileSize)
            {
                return ApiResults.Problem(Result.Failure(WalletTopUpErrors.ReceiptTooLarge));
            }

            byte[] content = await ReadBytesAsync(file, cancellationToken);
            Result<UploadWalletReceiptResponse> result = await sender.Send(
                new UploadWalletReceiptCommand(content, file.FileName),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerFinanceWrite)
        .DisableAntiforgery()
        .Produces<Result<UploadWalletReceiptResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wallets);
    }

    private static async Task<byte[]> ReadBytesAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using Stream stream = file.OpenReadStream();
        using var output = new MemoryStream();
        await stream.CopyToAsync(output, cancellationToken);
        return output.ToArray();
    }
}
