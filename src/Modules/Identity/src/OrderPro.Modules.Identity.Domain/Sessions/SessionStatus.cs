namespace OrderPro.Modules.Identity.Domain.Sessions;

public enum SessionStatus
{
    PendingDeviceValidation = 1,
    Active = 2,
    Revoked = 3,
    Expired = 4
}
