using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BusinessTwin.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace BusinessTwin.Api.Tests;

/// <summary>Changing the password from inside the app.</summary>
public class PasswordTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const string Current = "Correct-horse-1";
    private const string Next = "Battery-staple-2";

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    private static Task<HttpResponseMessage> Change(HttpClient client, string current, string next) =>
        client.PostAsJsonAsync("/api/auth/password", new { currentPassword = current, newPassword = next });

    private static async Task<string[]> FieldErrors(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return problem.GetProperty("errors").GetProperty(field).EnumerateArray().Select(e => e.GetString()!).ToArray();
    }

    private async Task<HttpStatusCode> SignIn(string email, string password)
    {
        var client = api.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        return (await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password })).StatusCode;
    }

    [Fact]
    public async Task The_new_password_works_and_the_old_one_does_not()
    {
        var email = NewEmail();
        var client = await api.SignedInClientAsync(email);

        Assert.Equal(HttpStatusCode.NoContent, (await Change(client, Current, Next)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, await SignIn(email, Next));
        Assert.Equal(HttpStatusCode.Unauthorized, await SignIn(email, Current));
    }

    [Fact]
    public async Task This_device_stays_signed_in_and_other_devices_are_signed_out()
    {
        var email = NewEmail();
        var laptop = await api.SignedInClientAsync(email);
        var phone = await api.AnotherDeviceAsync(email);

        Assert.Equal(HttpStatusCode.NoContent, (await Change(laptop, Current, Next)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("/api/auth/manage/info")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/auth/manage/info")).StatusCode);
        var sessions = await laptop.GetFromJsonAsync<JsonElement[]>("/api/auth/sessions");
        Assert.True(Assert.Single(sessions!).GetProperty("isCurrent").GetBoolean());
    }

    [Fact]
    public async Task A_wrong_current_password_is_refused_on_that_field()
    {
        var email = NewEmail();
        var client = await api.SignedInClientAsync(email);

        var errors = await FieldErrors(await Change(client, "Not-my-password-9", Next), "currentPassword");

        Assert.Contains("This is not your current password.", errors);
        Assert.Equal(HttpStatusCode.OK, await SignIn(email, Current));
    }

    [Fact]
    public async Task A_weak_new_password_is_refused_with_the_rules_it_breaks()
    {
        var client = await api.SignedInClientAsync(NewEmail());

        var errors = await FieldErrors(await Change(client, Current, "short"), "newPassword");

        Assert.NotEmpty(errors);
    }

    [Fact]
    public async Task The_same_password_again_is_refused()
    {
        var client = await api.SignedInClientAsync(NewEmail());

        var errors = await FieldErrors(await Change(client, Current, Current), "newPassword");

        Assert.Contains("Choose a password that is different from your current one.", errors);
    }

    [Fact]
    public async Task Signed_out_owners_cannot_change_a_password()
    {
        var client = api.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await Change(client, Current, Next)).StatusCode);
    }

    [Fact]
    public async Task Resetting_a_password_signs_out_every_device()
    {
        // The app has no "forgot password" endpoint (no email sender), but AppUserManager must still end every
        // session on a reset, so a future reset flow (or an admin reset) cannot leave a stolen session alive.
        var email = NewEmail();
        var laptop = await api.SignedInClientAsync(email);
        var phone = await api.AnotherDeviceAsync(email);

        var (scope, _) = api.NewDbContext();
        using (scope)
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByEmailAsync(email))!;
            var result = await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), Next);
            Assert.True(result.Succeeded);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await laptop.GetAsync("/api/auth/manage/info")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/auth/manage/info")).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_current_passwords_lock_the_account_even_for_the_right_one()
    {
        var email = NewEmail();
        var client = await api.SignedInClientAsync(email);

        for (var i = 0; i < 5; i++) await Change(client, "Wrong-password-9", Next);

        // Locked: even the right password is refused, both here and at sign-in.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Change(client, Current, Next)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await SignIn(email, Current));
    }
}
