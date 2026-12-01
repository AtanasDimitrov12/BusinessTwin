using BusinessTwin.Api.Contracts;
using BusinessTwin.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using BusinessTwin.Api.Infrastructure;

namespace BusinessTwin.Api.Controllers;

/// <summary>
/// Changes the signed-in owner's password. Unlike Identity's built-in <c>/manage/info</c>, this keeps the current
/// device signed in (a password change renews the security stamp, which would otherwise end this session too) and
/// signs out every other device straight away.
/// </summary>
[ApiController]
[Authorize]
[EnableRateLimiting(RateLimits.AuthPolicy)]
[Route("api/auth/password")]
public class PasswordController(
    OwnerScope owner,
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Change(ChangePasswordRequest request)
    {
        var user = await users.FindByIdAsync(owner.UserId);
        if (user is null) return NotFound();

        // Guessing the current password here counts towards the same lockout as signing in.
        if (await users.IsLockedOutAsync(user))
            return Problem("Too many wrong attempts. Try again in a few minutes.", statusCode: StatusCodes.Status429TooManyRequests);

        if (request.NewPassword == request.CurrentPassword)
        {
            ModelState.AddModelError("newPassword", "Choose a password that is different from your current one.");
            return ValidationProblem(ModelState);
        }

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                if (error.Code == nameof(IdentityErrorDescriber.PasswordMismatch))
                {
                    await users.AccessFailedAsync(user);
                    ModelState.AddModelError("currentPassword", "This is not your current password.");
                }
                else ModelState.AddModelError("newPassword", error.Description);
            }
            return ValidationProblem(ModelState);
        }
        await users.ResetAccessFailedCountAsync(user);

        // Other devices were signed out by AppUserManager. This device: a fresh sign-in with the new security stamp.
        await signIn.RefreshSignInAsync(user);
        return NoContent();
    }
}
