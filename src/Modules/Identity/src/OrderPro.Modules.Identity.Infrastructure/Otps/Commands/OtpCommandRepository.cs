using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.Otps;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Otps;

internal sealed class OtpCommandRepository(CommandRepositoryContext<IdentityDbContext> session, IOtpAtomicOperations atomic) : GenericCommandRepository<OtpCode, Guid, IdentityDbContext>(session), IOtpCommandRepository
{
    public Task<int> CountSendsSinceAsync(string? mobile, string? ipAddress, DateTime sinceUtc, CancellationToken cancellationToken = default) =>
        CountRelatedAsync<OtpSend>(
            send => send.CreatedAtUtc >= sinceUtc
                && (mobile == null || send.Mobile == mobile)
                && (ipAddress == null || send.IpAddress == ipAddress),
            cancellationToken);

    public void InsertSend(OtpSend send) => AddRelated(send);

    public Task InvalidateOpenAsync(string mobile, CancellationToken cancellationToken = default) =>
        InvalidateAsync(mobile, OtpPurpose.Login, cancellationToken);

    public Task InvalidateRegistrationAsync(string mobile, CancellationToken cancellationToken) =>
        InvalidateAsync(mobile, OtpPurpose.CustomerRegistration, cancellationToken);

    private Task<int> InvalidateAsync(string mobile, OtpPurpose purpose, CancellationToken cancellationToken) =>
        atomic.InvalidateAsync(mobile, purpose, cancellationToken);


    public Task<OtpCode?> GetCurrentAsync(string mobile, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        GetCurrentAsync(mobile, nowUtc, OtpPurpose.Login, cancellationToken);

    public Task<OtpCode?> GetCurrentRegistrationAsync(string mobile, DateTime nowUtc, CancellationToken cancellationToken) =>
        GetCurrentAsync(mobile, nowUtc, OtpPurpose.CustomerRegistration, cancellationToken);

    private Task<OtpCode?> GetCurrentAsync(string mobile, DateTime nowUtc, OtpPurpose purpose, CancellationToken cancellationToken) =>
        FirstDescendingWhereAsync(code => code.Mobile == mobile && code.Purpose == purpose && !code.IsUsed && code.ExpiresAtUtc > nowUtc, code => code.CreatedAtUtc, code => code.Id, cancellationToken);

    public Task<int> ConsumeAsync(Guid id, string codeHash, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        atomic.ConsumeAsync(id, codeHash, nowUtc, cancellationToken);

    public void InsertAttempt(OtpVerifyAttempt attempt) => AddRelated(attempt);

    public Task<int> CountAttemptsAsync(
        Guid? otpCodeId,
        string? ipAddress,
        bool hasChallenge,
        DateTime? sinceUtc,
        CancellationToken cancellationToken = default) =>
        CountRelatedAsync<OtpVerifyAttempt>(
            attempt => attempt.HasChallenge == hasChallenge
                && (otpCodeId == null || attempt.OtpCodeId == otpCodeId)
                && (ipAddress == null || attempt.IpAddress == ipAddress)
                && (sinceUtc == null || attempt.CreatedAtUtc >= sinceUtc),
            cancellationToken);
}
