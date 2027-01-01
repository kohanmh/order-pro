using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain;

public sealed class AgentTurn : AggregateRoot<Guid>
{
    private static readonly Regex RequestIdPattern = new(
        "^[A-Za-z0-9_-]{16,64}$",
        RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(250));

    private AgentTurn()
    {
    }

    private AgentTurn(Guid id) : base(id) { }


    public Guid ConversationId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string RequestFingerprint { get; private set; } = string.Empty;
    public TurnStatus Status { get; private set; }
    public string BusinessAction { get; private set; } = nameof(BusinessActionStatus.None);
    public string UserText { get; private set; } = string.Empty;
    public string? AssistantText { get; private set; }
    public Guid? ProcessingToken { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorMessage { get; private set; }
    public int? ErrorStatus { get; private set; }
    public int? RetryAfterSeconds { get; private set; }
    public string? ProviderTrace { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }

    public static Result<string> NormalizeRequestId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Convert.ToBase64String(RandomNumberGenerator.GetBytes(18))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        string trimmed = value.Trim();
        return RequestIdPattern.IsMatch(trimmed)
            ? trimmed
            : Result.Failure<string>(AssistantErrors.Invalid);
    }

    public static string Fingerprint(string text)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text ?? string.Empty));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static Result<AgentTurn> Start(
        Guid conversationId,
        string requestId,
        string userText,
        Guid processingToken,
        DateTime now)
    {
        string text = (userText ?? string.Empty).Trim();
        Result<string> normalized = NormalizeRequestId(requestId);
        if (normalized.IsFailure || conversationId == Guid.Empty || text.Length is 0 or > 8000)
        {
            return Result.Failure<AgentTurn>(AssistantErrors.Invalid);
        }

        return new AgentTurn(Guid.NewGuid())
        {
            ConversationId = conversationId,
            RequestId = normalized.Value,
            RequestFingerprint = Fingerprint(text),
            Status = TurnStatus.Running,
            BusinessAction = nameof(BusinessActionStatus.None),
            UserText = text,
            ProcessingToken = processingToken,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result EnsureFingerprint(string userText)
    {
        return string.Equals(RequestFingerprint, Fingerprint(userText), StringComparison.Ordinal)
            ? Result.Success()
            : Result.Failure(AssistantErrors.IdempotencyConflict);
    }

    public Result Complete(string assistantText, DateTime now, BusinessActionResult? action = null)
    {
        if (Status is TurnStatus.Completed or TurnStatus.Failed)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        string text = (assistantText ?? string.Empty).Trim();
        if (text.Length is 0 or > 8000)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        Status = TurnStatus.Completed;
        AssistantText = text;
        ProcessingToken = null;
        RetryAfterSeconds = null;
        CompletedAtUtc = now;
        UpdatedAtUtc = now;
        if (action is { Status: BusinessActionStatus.Failed })
        {
            BusinessAction = nameof(BusinessActionStatus.Failed);
            ErrorCode = action.Value.ErrorCode;
            ErrorMessage = action.Value.ErrorMessage;
            ErrorStatus = null;
        }
        else if (action is { Status: BusinessActionStatus.Succeeded })
        {
            BusinessAction = nameof(BusinessActionStatus.Succeeded);
            ErrorCode = null;
            ErrorMessage = null;
            ErrorStatus = null;
        }
        else
        {
            BusinessAction = nameof(BusinessActionStatus.None);
            ErrorCode = null;
            ErrorMessage = null;
            ErrorStatus = null;
        }

        return Result.Success();
    }

    public void RecordProvider(string? json)
    {
        string text = (json ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return;
        }

        ProviderTrace = text.Length <= 2000 ? text : text[..2000];
    }

    public Result Fail(string code, string message, int status, DateTime now, int? retryAfterSeconds = null)
    {
        if (Status is TurnStatus.Completed or TurnStatus.Failed)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        string errorCode = (code ?? string.Empty).Trim();
        string errorMessage = (message ?? string.Empty).Trim();
        if (errorCode.Length is 0 || errorMessage.Length is 0)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        Status = TurnStatus.Failed;
        BusinessAction = nameof(BusinessActionStatus.None);
        AssistantText = null;
        ProcessingToken = null;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        ErrorStatus = status;
        RetryAfterSeconds = retryAfterSeconds;
        CompletedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}
