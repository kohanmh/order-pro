using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;

public sealed class ProofOfDeliveryDeletionJob : Entity<Guid>
{
    private ProofOfDeliveryDeletionJob()
    {
    }

    private ProofOfDeliveryDeletionJob(Guid id) : base(id)
    {
    }

    public string StoredName { get; private set; } = null!;
    public ProofKind ProofKind { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTime? LastAttemptAtUtc { get; private set; }
    public Guid? ProcessingToken { get; private set; }
    public DateTime? ProcessingStartedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<ProofOfDeliveryDeletionJob> Enqueue(string storedName, ProofKind kind, DateTime now)
    {
        Result<string> name = ValidateName(storedName, kind);
        if (name.IsFailure)
        {
            return Result.Failure<ProofOfDeliveryDeletionJob>(name.Error);
        }

        return new ProofOfDeliveryDeletionJob(Guid.NewGuid())
        {
            StoredName = name.Value,
            ProofKind = kind,
            CreatedAtUtc = now
        };
    }

    public bool CanClaim(DateTime now, TimeSpan lease) =>
        !CompletedAtUtc.HasValue && (!ProcessingStartedAtUtc.HasValue || ProcessingStartedAtUtc + lease <= now);

    public Result<Guid> Claim(DateTime now, TimeSpan lease)
    {
        if (!CanClaim(now, lease))
        {
            return Result.Failure<Guid>(ProofErrors.JobBusy);
        }

        ProcessingToken = Guid.NewGuid();
        ProcessingStartedAtUtc = now;
        LastAttemptAtUtc = now;
        AttemptCount++;
        return ProcessingToken.Value;
    }

    public Result Complete(Guid token, DateTime now)
    {
        Result owner = EnsureOwner(token);
        if (owner.IsFailure)
        {
            return owner;
        }

        CompletedAtUtc = now;
        ProcessingToken = null;
        ProcessingStartedAtUtc = null;
        StoredName = string.Empty;
        return Result.Success();
    }

    public Result Release(Guid token)
    {
        Result owner = EnsureOwner(token);
        if (owner.IsFailure)
        {
            return owner;
        }

        ProcessingToken = null;
        ProcessingStartedAtUtc = null;
        return Result.Success();
    }

    private Result EnsureOwner(Guid token)
    {
        if (!ProcessingToken.HasValue || ProcessingToken != token)
        {
            return Result.Failure(ProofErrors.LeaseLost);
        }

        return Result.Success();
    }

    public static Result<string> ValidateName(string? value, ProofKind kind)
    {
        string raw = (value ?? string.Empty).Trim();
        if (raw.Contains('\\'))
        {
            return Result.Failure<string>(ProofErrors.InvalidStoredName);
        }

        string prefix = kind == ProofKind.Signature
            ? "proof_of_delivery/signatures/"
            : "proof_of_delivery/photos/";

        if (raw.Length <= prefix.Length
            || raw.Length > 1000
            || !raw.StartsWith(prefix, StringComparison.Ordinal)
            || raw.Contains("..", StringComparison.Ordinal)
            || raw.Contains('\0')
            || raw.Split('/').Any(x => x.Length == 0 || x is "." or ".."))
        {
            return Result.Failure<string>(ProofErrors.InvalidStoredName);
        }

        return raw;
    }
}
