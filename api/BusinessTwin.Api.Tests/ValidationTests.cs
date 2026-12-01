using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static BusinessTwin.Api.Tests.TestData;

namespace BusinessTwin.Api.Tests;

/// <summary>
/// Input that breaks a rule is refused with 400 (never a 500), says which field is wrong, and changes nothing.
/// Each case starts from a valid request and breaks exactly one thing, so a passing case proves that one rule.
/// </summary>
public class ValidationTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static JsonObject ValidPlan() => JsonSerializer.SerializeToNode(Plan())!.AsObject();
    private static JsonObject ValidBaseline() => JsonSerializer.SerializeToNode(Baseline())!.AsObject();
    private static JsonObject FirstChange(JsonObject plan) => plan["changes"]![0]!.AsObject();

    public static TheoryData<string, Action<JsonObject>> BrokenPlans => new()
    {
        { "horizon 0", p => p["horizonMonths"] = 0 },
        { "horizon above 36", p => p["horizonMonths"] = 37 },
        { "no changes", p => p["changes"] = new JsonArray() },
        { "eleven changes", p => p["changes"] = new JsonArray(Enumerable.Range(0, 11).Select(_ => JsonSerializer.SerializeToNode(Marketing())).ToArray()) },

        { "start month 0", p => FirstChange(p)["startMonth"] = 0 },
        { "start month after the horizon", p => FirstChange(p)["startMonth"] = 13 },
        { "unknown change type", p => FirstChange(p)["type"] = "loan" },
        { "hire without customers", p => FirstChange(p).Remove("customersPerMonth") },
        { "hire without employer cost", p => FirstChange(p).Remove("employerCostPerMonth") },
        { "negative employer cost", p => FirstChange(p)["employerCostPerMonth"] = "-1" },
        { "ramp-up of 0 months", p => FirstChange(p)["rampUpMonths"] = 0 },
        { "share above 100%", p => FirstChange(p)["newCustomerSharePercent"]!["optimistic"] = "101" },
        { "pessimistic above expected", p => FirstChange(p)["customersPerMonth"]!["pessimistic"] = "90" },
        { "money that is not a number", p => FirstChange(p)["employerCostPerMonth"] = "a lot" },
        { "money in exponent notation", p => FirstChange(p)["employerCostPerMonth"] = "3.5e3" },
        { "money with a comma", p => FirstChange(p)["employerCostPerMonth"] = "3,500" },
    };

    public static TheoryData<string, Action<JsonObject>> BrokenBaselines => new()
    {
        { "negative visits", b => b["visitsPerMonth"] = "-1" },
        { "service time 0", b => b["serviceTimeHours"] = "0" },
        { "price above the limit", b => b["averagePrice"] = "10001" },
        { "missing wages", b => b.Remove("wagesPerMonth") },
        { "source label for an unknown field", b => b["sources"] = new JsonObject { ["profit"] = "entered" } },
        { "unknown source label", b => b["sources"] = new JsonObject { ["averagePrice"] = "guessed" } },
        { "text instead of a number", b => b["cashOnHand"] = "plenty" },
    };

    private static StringContent Body(JsonNode node) => new(node.ToJsonString(), Encoding.UTF8, "application/json");

    [Theory]
    [MemberData(nameof(BrokenPlans))]
    public async Task A_broken_plan_is_refused_and_nothing_is_saved(string why, Action<JsonObject> breakIt)
    {
        var client = await OwnerWithBaselineAsync(api);
        var plan = ValidPlan();
        breakIt(plan);

        var saved = await client.PostAsync("/api/scenarios", Body(plan));
        var preview = await client.PostAsync("/api/scenarios/simulate", Body(plan));

        Assert.True(saved.StatusCode == HttpStatusCode.BadRequest, $"{why}: save answered {(int)saved.StatusCode}");
        Assert.True(preview.StatusCode == HttpStatusCode.BadRequest, $"{why}: preview answered {(int)preview.StatusCode}");
        var problem = await saved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.TryGetProperty("errors", out var errors) && errors.EnumerateObject().Any(), $"{why}: no field errors");
        Assert.Equal(0, (await Json(await client.GetAsync("/api/scenarios"))).GetArrayLength());
    }

    [Theory]
    [MemberData(nameof(BrokenBaselines))]
    public async Task A_broken_baseline_is_refused_and_the_stored_one_is_kept(string why, Action<JsonObject> breakIt)
    {
        var client = await OwnerWithBaselineAsync(api);
        var baseline = ValidBaseline();
        baseline["cashOnHand"] = "777";
        baseline["version"] = 0;
        breakIt(baseline);

        var response = await client.PutAsync("/api/baseline", Body(baseline));

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{why}: answered {(int)response.StatusCode}");
        var stored = await Json(await client.GetAsync("/api/baseline"));
        Assert.Equal(2000m, Money(stored.GetProperty("cashOnHand")));
        Assert.Equal(0, stored.GetProperty("version").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public async Task Results_over_a_period_outside_the_plan_are_refused(int months)
    {
        var client = await OwnerWithBaselineAsync(api);
        var plan = await Json(await client.PostAsJsonAsync("/api/scenarios", Plan(horizonMonths: 12)));

        var response = await client.GetAsync($"/api/scenarios/{plan.GetProperty("id").GetString()}/results?months={months}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("")]
    public async Task Malformed_json_is_a_400_not_a_500(string body)
    {
        var client = await OwnerWithBaselineAsync(api);

        var response = await client.PostAsync("/api/scenarios", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_body_that_is_not_json_is_refused()
    {
        var client = await OwnerWithBaselineAsync(api);

        var response = await client.PostAsync("/api/scenarios", new StringContent(JsonSerializer.Serialize(Plan()), Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task A_plan_needs_a_name_of_at_most_100_characters(string? name)
    {
        var client = await OwnerWithBaselineAsync(api);
        var plan = ValidPlan();
        plan["name"] = name;
        var tooLong = ValidPlan();
        tooLong["name"] = new string('x', 101);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/scenarios", Body(plan))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/scenarios", Body(tooLong))).StatusCode);
        Assert.Equal(0, (await Json(await client.GetAsync("/api/scenarios"))).GetArrayLength());
    }

    [Fact]
    public async Task Business_details_are_validated()
    {
        var client = await api.SignedInClientAsync(NewEmail());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/business", new { name = "", staffCount = 4 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/business", new { name = "Salon", staffCount = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/business", new { name = "Salon", staffCount = 51 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/business")).StatusCode);
    }
}
