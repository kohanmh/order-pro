using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

namespace OrderPro.Modules.Ordering.Presentation.Proofs;

internal static class ProofStreamResult
{
    public static IResult From(Result<ProofDownload> result, HttpContext httpContext)
    {
        if (result.IsFailure)
        {
            return Results.NotFound();
        }

        ProofDownload proof = result.Value;
        foreach ((string key, string value) in ProofDownloadPolicy.PrivateHeaders)
        {
            httpContext.Response.Headers[key] = value;
        }

        return Results.Stream(proof.Content, proof.ContentType, proof.DownloadName, enableRangeProcessing: false);
    }
}
