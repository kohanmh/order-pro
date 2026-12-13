using OrderPro.Modules.Identity.Domain.Otps;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Otps;

internal sealed class OtpRepository(IdentityDbContext context) : IOtpRepository
{
    public Task<int> CountSendsSinceAsync(string? mobile, string? ipAddress, DateTime sinceUtc, CancellationToken cancellationToken = default) =>
        context.OtpSends.CountAsync(
            send => send.CreatedAtUtc >= sinceUtc
                && (mobile == null || send.Mobile == mobile)
                && (ipAddress == null || send.IpAddress == ipAddress),
            cancellationToken);

    public void InsertSend(OtpSend send) => context.OtpSends.Add(send);

    public Task InvalidateOpenAsync(string mobile, CancellationToken cancellationToken = default) =>
        InvalidateAsync(mobile, OtpPurpose.Login, cancellationToken);

    public Task InvalidateRegistrationAsync(string mobile, CancellationToken cancellationToken) =>
        InvalidateAsync(mobile, OtpPurpose.CustomerRegistration, cancellationToken);

    private Task<int> InvalidateAsync(string mobile, OtpPurpose purpose, CancellationToken cancellationToken) =>
        context.OtpCodes
            .Where(code => code.Mobile == mobile && code.Purpose == purpose && !code.IsUsed)
            .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.IsUsed, true), cancellationToken);

    public void Insert(OtpCode code) => context.OtpCodes.Add(code);

    public Task<OtpCode?> GetCurrentAsync(string mobile, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        GetCurrentAsync(mobile, nowUtc, OtpPurpose.Login, cancellationToken);

    public Task<OtpCode?> GetCurrentRegistrationAsync(string mobile, DateTime nowUtc, CancellationToken cancellationToken) =>
        GetCurrentAsync(mobile, nowUtc, OtpPurpose.CustomerRegistration, cancellationToken);

    private Task<OtpCode?> GetCurrentAsync(string mobile, DateTime nowUtc, OtpPurpose purpose, CancellationToken cancellationToken) =>
        context.OtpCodes
            .Where(code => code.Mobile == mobile && code.Purpose == purpose && !code.IsUsed && code.ExpiresAtUtc > nowUtc)
            .OrderByDescending(code => code.CreatedAtUtc)
            .ThenByDescending(code => code.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> ConsumeAsync(Guid id, string codeHash, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        context.OtpCodes
            .Where(code => code.Id == id && code.CodeHash == codeHash && !code.IsUsed && code.ExpiresAtUtc > nowUtc)
            .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.IsUsed, true), cancellationToken);

    public void InsertAttempt(OtpVerifyAttempt attempt) => context.OtpVerifyAttempts.Add(attempt);

    public Task<int> CountAttemptsAsync(
        Guid? otpCodeId,
        string? ipAddress,
        bool hasChallenge,
        DateTime? sinceUtc,
        CancellationToken cancellationToken = default) =>
        context.OtpVerifyAttempts.CountAsync(
            attempt => attempt.HasChallenge == hasChallenge
                && (otpCodeId == null || attempt.OtpCodeId == otpCodeId)
                && (ipAddress == null || attempt.IpAddress == ipAddress)
                && (sinceUtc == null || attempt.CreatedAtUtc >= sinceUtc),
            cancellationToken);
}
