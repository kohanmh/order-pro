namespace OrderPro.BuildingBlocks.Application.Idempotency;

public enum BusinessIdempotencyStatus { Available, Reserved, Replay, Conflict, Incomplete }

public record BusinessIdempotencyResult(BusinessIdempotencyStatus Status, Guid? ResourceId = null, string? Payload = null);
