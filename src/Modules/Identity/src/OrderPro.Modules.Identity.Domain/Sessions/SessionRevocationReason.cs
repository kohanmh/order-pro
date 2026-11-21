namespace OrderPro.Modules.Identity.Domain.Sessions;

public enum SessionRevocationReason
{
    Logout = 1,
    LogoutAll = 2,
    DeviceRemoved = 3,
    PasswordChanged = 4,
    RoleChanged = 5,
    SecurityStampChanged = 6,
    SecurityViolation = 7,
    AdminRevoked = 8,
    AccessWindowExpired = 9,
    RefreshTokenReuseDetected = 10
}
