using System.Net.Http.Json;
using System.Text.Json;
using static BusinessTwin.Api.Tests.TestData;

namespace BusinessTwin.Api.Tests;

/// <summary>
/// What the owner sees comes back from the API exactly as the engine calculated it: money as exact decimal strings,
/// figures that match hand-worked values, and the same numbers whichever endpoint produced them.
/// </summary>
public class ResultsTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_baseline_summary_matches_the_hand_worked_salon()
    {
        var client = await OwnerWithBaselineAsync(api);

        var s = await Json(await client.GetAsync("/api/baseline/summary"));

        Assert.Equal(480m, Money(s.GetProperty("capacity")));
        Assert.Equal(400m, Money(s.GetProperty("servicesDelivered")));
        Assert.Equal(80m, Money(s.GetProperty("unusedCapacity")));
        Assert.Equal(0m, Money(s.GetProperty("unservedDemand")));
        Assert.Equal(15_200m, Money(s.GetProperty("revenue")));
        Assert.Equal(2_000m, Money(s.GetProperty("variableCosts")));
        Assert.Equal(13_200m, Money(s.GetProperty("contribution")));
        Assert.Equal(12_100m, Money(s.GetProperty("fixedCosts")));
        Assert.Equal(1_100m, Money(s.GetProperty("monthlyResult")));
        Assert.Equal(3_100m, Money(s.GetProperty("cashAfterOneMonth")));
    }

    [Fact]
    public async Task Cents_survive_the_round_trip_exactly()
    {
        // 0.1 + 0.2 is not 0.3 in binary floating point; with decimals end to end it is.
        var client = await OwnerWithBaselineAsync(api);
        var baseline = JsonSerializer.SerializeToNode(Baseline())!.AsObject();
        baseline["averagePrice"] = "38.10";
        baseline["costPerService"] = "0.20";
        baseline["version"] = 0;

        await Json(await client.PutAsync("/api/baseline", new StringContent(baseline.ToJsonString(), System.Text.Encoding.UTF8, "application/json")));
        var s = await Json(await client.GetAsync("/api/baseline/summary"));

        Assert.Equal("15240", s.GetProperty("revenue").GetString());        // 400 × 38.10
        Assert.Equal("80", s.GetProperty("variableCosts").GetString());     // 400 × 0.20
        Assert.Equal("15160", s.GetProperty("contribution").GetString());
    }

    [Fact]
    public async Task Previewing_saves_nothing_and_gives_the_same_numbers_as_the_saved_plan()
    {
        var client = await OwnerWithBaselineAsync(api);
        var changes = new[] { Hire(), Marketing(startMonth: 4) };

        var preview = await Json(await client.PostAsJsonAsync("/api/scenarios/simulate", new { horizonMonths = 12, changes }));
        Assert.Equal(0, (await Json(await client.GetAsync("/api/scenarios"))).GetArrayLength());

        var plan = await Json(await client.PostAsJsonAsync("/api/scenarios", Plan(changes: changes)));
        var saved = await Json(await client.GetAsync($"/api/scenarios/{plan.GetProperty("id").GetString()}/results"));

        Assert.Equal(preview.GetRawText(), saved.GetRawText());
    }

    [Fact]
    public async Task A_shorter_comparison_period_equals_the_first_months_of_the_full_run()
    {
        var client = await OwnerWithBaselineAsync(api);
        var plan = await Json(await client.PostAsJsonAsync("/api/scenarios", Plan(horizonMonths: 12, changes: [Hire(), Marketing(startMonth: 9)])));
        var id = plan.GetProperty("id").GetString();

        var full = await Json(await client.GetAsync($"/api/scenarios/{id}/results"));
        var six = await Json(await client.GetAsync($"/api/scenarios/{id}/results?months=6"));

        Assert.Equal(6, six.GetProperty("horizonMonths").GetInt32());
        for (var c = 0; c < 3; c++)
        {
            var fullMonths = full.GetProperty("cases")[c].GetProperty("months").EnumerateArray().Take(6).Select(m => m.GetRawText());
            var sixMonths = six.GetProperty("cases")[c].GetProperty("months").EnumerateArray().Select(m => m.GetRawText());
            Assert.Equal(fullMonths, sixMonths);
        }
    }

    [Fact]
    public async Task Every_month_below_zero_cash_is_listed_as_a_shortfall_and_no_other()
    {
        var client = await api.SignedInClientAsync(NewEmail());
        await Json(await client.PutAsJsonAsync("/api/business", new { name = "Tight salon", staffCount = 4 }));
        await Json(await client.PutAsJsonAsync("/api/baseline", Baseline(cashOnHand: "500")));

        var result = await Json(await client.PostAsJsonAsync("/api/scenarios/simulate", new { horizonMonths = 12, changes = new[] { Hire() } }));

        var anyShortfall = false;
        foreach (var @case in result.GetProperty("cases").EnumerateArray())
        {
            var belowZero = @case.GetProperty("months").EnumerateArray()
                .Select((m, i) => (Month: i + 1, Cash: Money(m.GetProperty("cashAtEnd")), Flag: m.GetProperty("cashShortfall").GetBoolean()))
                .ToList();
            Assert.All(belowZero, m => Assert.Equal(m.Cash < 0, m.Flag));
            var listed = @case.GetProperty("shortfallMonths").EnumerateArray().Select(x => x.GetInt32());
            Assert.Equal(belowZero.Where(m => m.Cash < 0).Select(m => m.Month), listed);
            anyShortfall |= belowZero.Any(m => m.Flag);
        }
        Assert.True(anyShortfall, "The test salon should run short of cash in at least one case; otherwise this test proves nothing.");
    }

    [Fact]
    public async Task Cases_come_back_in_pessimistic_expected_optimistic_order_with_ordered_results()
    {
        var client = await OwnerWithBaselineAsync(api);

        var result = await Json(await client.PostAsJsonAsync("/api/scenarios/simulate", new { horizonMonths = 12, changes = new[] { Hire() } }));

        var cases = result.GetProperty("cases").EnumerateArray().ToList();
        Assert.Equal(["pessimistic", "expected", "optimistic"], cases.Select(c => c.GetProperty("case").GetString()));
        var totals = cases.Select(c => Money(c.GetProperty("summary").GetProperty("totalResult"))).ToList();
        Assert.True(totals[0] <= totals[1] && totals[1] <= totals[2], $"Totals out of order: {string.Join(", ", totals)}");
    }
}
