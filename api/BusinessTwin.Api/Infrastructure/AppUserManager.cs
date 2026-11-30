using BusinessTwin.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BusinessTwin.Api.Infrastructure;

/// <summary>
/// Identity's user manager with one rule added: a new password ends the account's sessions straight away.
/// Changing it (signed in) signs out every other device; resetting it (forgot password, not signed in) signs out
/// every device. This covers every way to set a password: our <c>/api/auth/password</c> and Identity's built-in
/// <c>/manage/info</c> and <c>/resetPassword</c>. Without it, other devices would stay signed in until Identity's
/// periodic security-stamp check.
/// </summary>
public sealed class AppUserManager(
    IUserStore<AppUser> store,
    IOptions<IdentityOptions> options,
    IPasswordHasher<AppUser> hasher,
    IEnumerable<IUserValidator<AppUser>> userValidators,
    IEnumerable<IPasswordValidator<AppUser>> passwordValidators,
    ILookupNormalizer normalizer,
    IdentityErrorDescriber errors,
    IServiceProvider services,
    ILogger<UserManager<AppUser>> logger,
    AppDbContext db,
    IHttpContextAccessor http)
    : UserManager<AppUser>(store, options, hasher, userValidators, passwordValidators, normalizer, errors, services, logger)
{
    public override async Task<IdentityResult> ChangePasswordAsync(AppUser user, string currentPassword, string newPassword)
    {
        var result = await base.ChangePasswordAsync(user, currentPassword, newPassword);
        if (result.Succeeded) await EndSessionsAsync(user, keep: CurrentSessionId());
        return result;
    }

    public override async Task<IdentityResult> ResetPasswordAsync(AppUser user, string token, string newPassword)
    {
        var result = await base.ResetPasswordAsync(user, token, newPassword);
        if (result.Succeeded) await EndSessionsAsync(user, keep: null);
        return result;
    }

    private Guid? CurrentSessionId() =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(SessionStore.SessionIdClaim)?.Value, out var id) ? id : null;

    private Task EndSessionsAsync(AppUser user, Guid? keep) =>
        db.Sessions.Where(s => s.UserId == user.Id && s.Id != keep).ExecuteDeleteAsync();
}
