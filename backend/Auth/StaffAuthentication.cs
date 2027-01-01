using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Auth;

/// <summary>The signed-in staff member. Level is the best (lowest) hierarchy level among their roles.</summary>
public record CurrentUser(int UserId, string Username, string FullName, int Level, bool MustChangePassword, string[] Roles, string[] Permissions);

/// <summary>
/// Reads the login cookie. Rights are loaded from the database on every request, so suspending a user
/// or changing a role takes effect immediately.
/// </summary>
public class StaffAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    UserRepository users, TimeProvider time)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Scheme_ = "Staff";
    public const string Cookie = "sc_staff";
    public static readonly TimeSpan LoginLifetime = TimeSpan.FromHours(12);

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Cookies[Cookie] is not { Length: > 0 } token) return AuthenticateResult.NoResult();
        var user = await users.FindByToken(Tokens.Hash(token), time.Now());
        if (user is null) return AuthenticateResult.Fail("Login expired");

        Context.Items[typeof(CurrentUser)] = user;
        var identity = new ClaimsIdentity(Scheme_);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()));
        // Until a temporary password is changed the user may do nothing else.
        if (!user.MustChangePassword)
            identity.AddClaims(user.Permissions.Select(p => new Claim(Permissions.ClaimType, p)));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme_));
    }
}

public static class CurrentUserExtensions
{
    public static CurrentUser StaffUser(this HttpContext context) =>
        context.Items[typeof(CurrentUser)] as CurrentUser ?? throw new AppException(401, "Please log in.");
}
