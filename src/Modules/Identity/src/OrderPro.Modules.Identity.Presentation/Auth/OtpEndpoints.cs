using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Installations.Commands.TrackInstallation;
using OrderPro.Modules.Identity.Application.Installations.Queries.GetInstallStats;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;
using OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;
using OrderPro.Modules.Identity.Domain.Installations;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class OtpEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/send-otp", async (RequestOtpBody request, HttpContext httpContext, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<RequestOtpResponse> result = await sender.Send(
                new RequestOtpCommand(request.Mobile, ClientIp(httpContext)),
                cancellationToken);
            return ToResult(result);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);

        app.MapPost("auth/verify-otp", async (VerifyOtpBody request, HttpContext httpContext, ISender sender, CancellationToken cancellationToken) =>
        {
            if (!AuthClients.TryRead(httpContext.Request, out string clientId))
            {
                return AuthClients.InvalidClient();
            }

            Result<VerifyOtpResponse> result = await sender.Send(
                new VerifyOtpCommand(
                    clientId,
                    request.Mobile,
                    request.Code,
                    request.DeviceId,
                    request.DeviceName,
                    ClientIp(httpContext),
                    httpContext.Request.Headers.UserAgent.ToString()),
                cancellationToken);
            if (result.IsFailure)
            {
                return ToResult(result);
            }

            if (result.Value.DevicePending)
            {
                return Results.Json(
                    new { success = true, devicePending = true, userId = result.Value.UserId },
                    statusCode: StatusCodes.Status202Accepted);
            }

            return result.Value.Tokens is null
                ? Results.Problem(
                    statusCode: StatusCodes.Status502BadGateway,
                    title: IdentityProviderErrors.UserTokenIssueFailed.Code,
                    detail: IdentityProviderErrors.UserTokenIssueFailed.Description)
                : Results.Ok(result.Value.Tokens);
        })
        .AllowAnonymous()
        .Produces<UserLoginResponse>()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);

        app.MapPost("auth/installations", async (
            TrackBody request,
            HttpContext httpContext,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new TrackInstallationCommand(
                    claims.GetUserId(),
                    request.DeviceId,
                    request.Platform,
                    httpContext.Request.Headers.UserAgent.ToString()),
                cancellationToken);
            return result.Match(() => Results.Ok(new { success = true }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);

        app.MapGet("auth/installations/stats", async (ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<InstallStats> result = await sender.Send(new GetInstallStatsQuery(claims.GetUserId()), cancellationToken);
            if (result.IsFailure && result.Error.Code == "Installations.Forbidden")
            {
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: result.Error.Code, detail: result.Error.Description);
            }

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    private static string ClientIp(HttpContext httpContext)
    {
        string forwarded = httpContext.Request.Headers["X-Forwarded-For"].ToString();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            string[] parts = forwarded.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0)
            {
                return parts[^1];
            }
        }

        string realIp = httpContext.Request.Headers["X-Real-IP"].ToString();
        if (!string.IsNullOrWhiteSpace(realIp))
        {
            return realIp.Trim();
        }

        return httpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
    }

    private static IResult ToResult<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return Results.Ok(result.Value);
        }

        int status = result.Error.Code switch
        {
            "Otp.IpRateLimited" or "Otp.MobileRateLimited" or "Otp.DailyLimited" or "Otp.DailyIpLimited" or "Otp.VerifyRateLimited"
                => StatusCodes.Status429TooManyRequests,
            "Otp.SmsUnavailable" => StatusCodes.Status503ServiceUnavailable,
            "Otp.NotAllowed" => StatusCodes.Status403Forbidden,
            _ => 0
        };
        return status == 0
            ? ApiResults.Problem(result)
            : Results.Problem(statusCode: status, title: result.Error.Code, detail: result.Error.Description);
    }

    internal sealed class RequestOtpBody
    {
        public string Mobile { get; init; } = string.Empty;
    }

    internal sealed class VerifyOtpBody
    {
        public string Mobile { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public Guid DeviceId { get; init; }
        public string? DeviceName { get; init; }
    }

    internal sealed class TrackBody
    {
        public string DeviceId { get; init; } = string.Empty;
        public string? Platform { get; init; }
    }
}
