using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;
using OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class OtpEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/send-otp", async (RequestOtpBody request, HttpContext httpContext, ISender sender, CancellationToken cancellationToken) =>
        {
            bool customer = AuthClients.TryRead(httpContext.Request, out string clientId) && clientId == AuthClients.Customer;
            Result<RequestOtpResponse> result = await sender.Send(
                new RequestOtpCommand(request.Mobile, ClientIp(httpContext), DetectCustomerRegistration: customer),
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
            return ToLoginResult(result);
        })
        .AllowAnonymous()
        .Produces<UserLoginResponse>()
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

    internal static IResult ToLoginResult(Result<VerifyOtpResponse> result)
    {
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
    }

    internal static IResult ToResult<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return Results.Ok(result.Value);
        }

        int status = result.Error.Code switch
        {
            "Otp.IpRateLimited" or "Otp.MobileRateLimited" or "Otp.DailyLimited" or "Otp.DailyIpLimited" or "Otp.VerifyRateLimited"
                => StatusCodes.Status429TooManyRequests,
            "Otp.SmsUnavailable"
                or "Shahkar.Unavailable"
                or "Shahkar.Timeout"
                or "Shahkar.AuthenticationFailed"
                or "Shahkar.AccessDenied"
                or "Shahkar.ProviderError"
                or "Shahkar.InvalidResponse"
                or "Shahkar.Misconfigured"
                or "IdentityInquiry.Unavailable"
                or "IdentityInquiry.Timeout"
                or "IdentityInquiry.AuthenticationFailed"
                or "IdentityInquiry.ProviderError"
                or "IdentityInquiry.InvalidResponse"
                or "IdentityInquiry.Misconfigured"
                or "PostalInquiry.Unavailable"
                or "PostalInquiry.Timeout"
                or "PostalInquiry.ProviderError"
                or "PostalInquiry.InvalidResponse"
                or "PostalInquiry.Misconfigured"
                => StatusCodes.Status503ServiceUnavailable,
            "Shahkar.VerificationFailed"
                or "Shahkar.UnsupportedProvider"
                or "IdentityInquiry.ProviderDisabled"
                or "IdentityInquiry.UnsupportedProvider"
                or "PostalInquiry.ProviderDisabled"
                or "PostalInquiry.UnsupportedProvider"
                or "Registration.ShahkarMismatch"
                or "Registration.IdentityUnavailable"
                or "Registration.PersonDeceased"
                or "Registration.InquiryRequired"
                or "Registration.InquiryExpired"
                or "Registration.InquiryMismatch"
                or "Registration.InvalidNationalCode"
                or "Registration.InvalidVerificationId"
                or "Registration.InvalidBirthDate"
                => StatusCodes.Status400BadRequest,
            "Otp.NotAllowed" => StatusCodes.Status403Forbidden,
            "Registration.Required" => StatusCodes.Status409Conflict,
            _ => 0
        };
        return status == 0
            ? ApiResults.Problem(result)
            : Results.Problem(statusCode: status, title: result.Error.Code, detail: result.Error.Description,
                extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
    }

    internal sealed class RequestOtpBody
    {
        public string Mobile { get; init; } = string.Empty;
    }

    internal sealed class VerifyOtpBody
    {
        public string Mobile { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public Guid? DeviceId { get; init; }
        public string? DeviceName { get; init; }
    }
}
