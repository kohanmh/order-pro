using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Sessions;

internal static class SessionLifetime
{
    public static readonly TimeSpan DefaultRefreshLifetime = TimeSpan.FromDays(30);

    public static TimeSpan ResolveRefreshLifetime(UserLoginResponse login)
    {
        if (login.RefreshExpiresIn is int refreshSeconds && refreshSeconds > 0)
        {
            return TimeSpan.FromSeconds(refreshSeconds);
        }

        if (login.ExpiresIn > 0)
        {
            var fromAccess = TimeSpan.FromSeconds(login.ExpiresIn);
            return fromAccess > DefaultRefreshLifetime ? fromAccess : DefaultRefreshLifetime;
        }

        return DefaultRefreshLifetime;
    }
}
