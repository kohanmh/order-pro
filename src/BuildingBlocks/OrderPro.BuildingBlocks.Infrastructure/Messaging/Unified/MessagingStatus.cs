namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal enum InboxStatus : byte
{
    Pending = 0,
    Processing = 1,
    RetryScheduled = 2,
    Processed = 3,
    DeadLetter = 4
}

internal enum OutboxStatus : byte
{
    Pending = 0,
    Publishing = 1,
    Published = 2,
    AwaitingConfirmation = 3,
    Confirmed = 4,
    RetryScheduled = 5,
    DeadLetter = 6
}

internal enum EventKind : byte
{
    Domain = 0,
    Integration = 1,
    Confirmation = 2
}
