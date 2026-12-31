using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.Infrastructure.Otps;

// Only the existing conditional single-statement mutations are permitted.
internal interface IOtpAtomicOperations
{
    Task<int> InvalidateAsync(string mobile, OtpPurpose purpose, CancellationToken cancellationToken);
    Task<int> ConsumeAsync(Guid id, string codeHash, DateTime nowUtc, CancellationToken cancellationToken);
}
