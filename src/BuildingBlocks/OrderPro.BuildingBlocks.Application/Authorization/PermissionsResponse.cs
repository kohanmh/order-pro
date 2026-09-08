namespace OrderPro.BuildingBlocks.Application.Authorization;

public sealed record PermissionsResponse(
    Guid UserId,
    HashSet<string> Permissions);
