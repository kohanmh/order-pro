using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Otps;

public interface IOtpSmsSender
{
    Task<Result> SendAsync(string mobile, string code, string idempotencyKey, CancellationToken cancellationToken);
}
