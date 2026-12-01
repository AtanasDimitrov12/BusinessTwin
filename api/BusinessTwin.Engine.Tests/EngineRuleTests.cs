namespace BusinessTwin.Engine.Tests;

/// <summary>
/// Hand-worked edge cases that mutation testing (Stryker.NET) showed were not pinned down: a service time other than
/// one hour, cash of exactly zero, break-even visits with combined and stacked changes, and the engine's own input
/// checks. Each test names the mistake it catches.
/// </summary>
public class EngineRuleTests
{
    // 360 staff hours, 45-minute services → capacity 360 / 0.75 = 480 visits (360 × 0.75 would be 270).
    private static readonly Baseline QuickCuts = new(
        VisitsPerMonth: 500m, AveragePrice: 30m, CostPerService: 5m, StaffHoursPerMonth: 360m,
        ServiceTimeHours: 0.75m, WagesPerMonth: 8_000m, OtherFixedCostsPerMonth: 2_000m, CashOnHand: 1_000m);

    private static MonthResult FirstMonth(Baseline b) => ScenarioEngine.SummariseBaseline(b);

    [Fact]
    public void Capacity_is_staff_hours_divided_by_service_time()
    {
        var m = FirstMonth(QuickCuts);

        Assert.Equal(480m, m.Capacity);
        Assert.Equal(480m, m.ServicesDelivered); // demand 500 > capacity 480
        Assert.Equal(20m, m.UnservedDemand);
        Assert.Equal(1m, m.Utilisation);
    }

    [Fact]
    public void A_hire_adds_its_hours_divided_by_service_time()
    {
        // +60 h at 0.75 h per visit = +80 visits of capacity → 560.
        var hire = new HireChange(1, 60m, 1_000m, Estimate.Certain(0m), Estimate.Certain(0m));

        var month = ScenarioEngine.Simulate(new ScenarioInput(QuickCuts, [hire], 1)).For(Case.Expected).Months[0];

        Assert.Equal(560m, month.Capacity);
    }

    [Fact]
    public void Cash_of_exactly_zero_is_not_a_shortfall()
    {
        // Result per month: 480 × (30 − 5) = 12,000 − 10,000 fixed = 2,000. Starting at −2,000 → exactly 0 after month 1.
        var b = QuickCuts with { CashOnHand = -2_000m };

        var months = ScenarioEngine.Simulate(new ScenarioInput(b, [], 2)).Baseline;

        Assert.Equal(0m, months[0].CashAtEnd);
        Assert.False(months[0].CashShortfall);
        Assert.Equal(2_000m, months[1].CashAtEnd);
    }

    [Fact]
    public void Break_even_visits_cover_the_hire_and_the_marketing_together()
    {
        // Added fixed cost 1,500 (hire) + 500 (marketing) = 2,000; contribution per visit 30 − 5 = 25 → 80 visits.
        var hire = new HireChange(1, 60m, 1_500m, Estimate.Certain(10m), Estimate.Certain(0.5m));
        var marketing = new MarketingChange(1, 500m, Estimate.Certain(10m));

        var d = ScenarioEngine.Simulate(new ScenarioInput(QuickCuts, [hire, marketing], 3)).For(Case.Expected).Drivers;

        Assert.Equal(80m, d.BreakEvenNewVisitsPerMonth);
    }

    [Fact]
    public void Break_even_visits_use_the_latest_price_change()
    {
        // Price changes in month 1 (€35) and month 2 (€55): the plan ends at €55 → 2,000 / (55 − 5) = 40 visits.
        // With the first price it would be 2,000 / 30 ≈ 66.7, with the baseline price 80.
        var marketing = new MarketingChange(1, 2_000m, Estimate.Certain(0m));
        var later = new PriceChange(2, 55m, Estimate.Certain(0m));
        var earlier = new PriceChange(1, 35m, Estimate.Certain(0m));

        var d = ScenarioEngine.Simulate(new ScenarioInput(QuickCuts, [later, marketing, earlier], 3)).For(Case.Expected).Drivers;

        Assert.Equal(40m, d.BreakEvenNewVisitsPerMonth);
    }

    [Fact]
    public void There_is_no_break_even_when_a_visit_earns_nothing()
    {
        // New price equals the cost per service: no number of extra visits can pay for the hire.
        var hire = new HireChange(1, 60m, 1_500m, Estimate.Certain(10m), Estimate.Certain(0.5m));
        var price = new PriceChange(1, 5m, Estimate.Certain(0m));

        var d = ScenarioEngine.Simulate(new ScenarioInput(QuickCuts, [hire, price], 3)).For(Case.Expected).Drivers;

        Assert.Null(d.BreakEvenNewVisitsPerMonth);
    }

    [Fact]
    public void A_hire_without_ramp_up_is_at_full_speed_from_its_first_month()
    {
        var hire = new HireChange(StartMonth: 2, 60m, 0m, Estimate.Certain(40m), Estimate.Certain(0.5m), RampUpMonths: 1);

        Assert.Equal(0m, hire.RampFactor(1));
        Assert.Equal(1m, hire.RampFactor(2));
        Assert.Equal(1m, hire.RampFactor(12));
    }

    [Fact]
    public void A_hire_ramps_up_in_equal_steps()
    {
        var hire = new HireChange(StartMonth: 3, 60m, 0m, Estimate.Certain(40m), Estimate.Certain(0.5m), RampUpMonths: 4);

        Assert.Equal([0m, 0m, 0.25m, 0.5m, 0.75m, 1m, 1m], Enumerable.Range(1, 7).Select(hire.RampFactor));
    }

    public static TheoryData<string, Func<ScenarioInput>, string> InvalidInputs => new()
    {
        { "horizon 0", () => new ScenarioInput(QuickCuts, [], 0), "Horizon must be 1 to 36 months." },
        { "horizon 37", () => new ScenarioInput(QuickCuts, [], 37), "Horizon must be 1 to 36 months." },
        { "service time 0", () => new ScenarioInput(QuickCuts with { ServiceTimeHours = 0m }, [], 12), "Service time must be greater than zero." },
        { "negative service time", () => new ScenarioInput(QuickCuts with { ServiceTimeHours = -1m }, [], 12), "Service time must be greater than zero." },
        { "change before month 1", () => new ScenarioInput(QuickCuts, [new MarketingChange(0, 1m, Estimate.Certain(1m))], 12), "Every change must start within the horizon." },
        { "change after the horizon", () => new ScenarioInput(QuickCuts, [new MarketingChange(13, 1m, Estimate.Certain(1m))], 12), "Every change must start within the horizon." },
        { "ramp-up of 0 months", () => new ScenarioInput(QuickCuts, [new HireChange(1, 1m, 1m, Estimate.Certain(1m), Estimate.Certain(1m), 0)], 12), "Ramp-up must be at least one month." },
    };

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public void The_engine_refuses_input_that_breaks_a_rule_with_a_clear_message(string why, Func<ScenarioInput> input, string message)
    {
        var error = Assert.Throws<InvalidScenarioException>(() => ScenarioEngine.Simulate(input()));
        Assert.True(error.Message == message, $"{why}: \"{error.Message}\"");
    }

    [Fact]
    public void The_baseline_summary_checks_its_input_too() =>
        Assert.Equal("Service time must be greater than zero.",
            Assert.Throws<InvalidScenarioException>(() => ScenarioEngine.SummariseBaseline(QuickCuts with { ServiceTimeHours = 0m })).Message);

    [Fact]
    public void A_shorter_period_outside_the_plan_says_which_months_are_allowed() =>
        Assert.Equal("Months must be 1 to 12.",
            Assert.Throws<InvalidScenarioException>(() => new ScenarioInput(QuickCuts, [], 12).FirstMonths(13)).Message);
}
