using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static BusinessTwin.Api.Tests.TestData;

namespace BusinessTwin.Api.Tests;

/// <summary>
/// One salon can never see or change another salon's data (rule 10, OWASP A01 Broken Access Control). Another owner's
/// plan must look exactly like a plan that does not exist (404), so ids cannot even be probed.
/// </summary>
public class OwnershipTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<(HttpClient Alice, string PlanId, HttpClient Bob)> TwoOwnersAsync()
    {
        var alice = await OwnerWithBaselineAsync(api);
        var plan = await Json(await alice.PostAsJsonAsync("/api/scenarios", Plan("Alice's plan")));
        var bob = await OwnerWithBaselineAsync(api);
        return (alice, plan.GetProperty("id").GetString()!, bob);
    }

    [Fact]
    public async Task Another_owner_cannot_read_change_run_or_delete_my_plan()
    {
        var (alice, planId, bob) = await TwoOwnersAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/scenarios/{planId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/scenarios/{planId}/results")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PutAsJsonAsync($"/api/scenarios/{planId}", Plan("Hijacked", version: 0))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/scenarios/{planId}")).StatusCode);

        // Same answer as for an id that does not exist at all.
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/scenarios/{Guid.NewGuid()}")).StatusCode);

        // Alice's plan is untouched.
        var mine = await Json(await alice.GetAsync($"/api/scenarios/{planId}"));
        Assert.Equal("Alice's plan", mine.GetProperty("name").GetString());
        Assert.Equal(0, mine.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task Lists_only_show_my_own_plans()
    {
        var (_, planId, bob) = await TwoOwnersAsync();
        await Json(await bob.PostAsJsonAsync("/api/scenarios", Plan("Bob's plan")));

        var bobsPlans = await Json(await bob.GetAsync("/api/scenarios"));

        var names = bobsPlans.EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Bob's plan"], names);
        Assert.DoesNotContain(bobsPlans.EnumerateArray(), p => p.GetProperty("id").GetString() == planId);
    }

    [Fact]
    public async Task Saving_my_baseline_never_changes_another_owners_baseline()
    {
        var (alice, _, bob) = await TwoOwnersAsync();
        var bobs = await Json(await bob.GetAsync("/api/baseline"));

        await Json(await bob.PutAsJsonAsync("/api/baseline", Baseline(cashOnHand: "99999", version: bobs.GetProperty("version").GetInt32())));

        var alices = await Json(await alice.GetAsync("/api/baseline"));
        Assert.Equal(2000m, Money(alices.GetProperty("cashOnHand")));
    }

    [Fact]
    public async Task Deleting_my_business_leaves_other_owners_alone()
    {
        var (alice, planId, bob) = await TwoOwnersAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await bob.DeleteAsync("/api/business")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync("/api/business")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync($"/api/scenarios/{planId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync("/api/business")).StatusCode);
    }

    [Fact]
    public async Task An_owner_without_a_baseline_cannot_create_or_simulate_plans()
    {
        var newcomer = await api.SignedInClientAsync(NewEmail());

        Assert.Equal(HttpStatusCode.NotFound, (await newcomer.GetAsync("/api/baseline")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await newcomer.PutAsJsonAsync("/api/baseline", Baseline())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await newcomer.PostAsJsonAsync("/api/scenarios", Plan())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await newcomer.PostAsJsonAsync("/api/scenarios/simulate", new { horizonMonths = 12, changes = new[] { Hire() } })).StatusCode);
        var list = await Json(await newcomer.GetAsync("/api/scenarios"));
        Assert.Equal(JsonValueKind.Array, list.ValueKind);
        Assert.Equal(0, list.GetArrayLength());
    }
}
