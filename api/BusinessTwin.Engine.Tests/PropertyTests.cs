namespace BusinessTwin.Engine.Tests;

/// <summary>
/// Property-based tests: rules of the calculation model (docs/calculation-model.md) that must hold for every valid
/// input, checked on a few thousand random but valid salons and plans. The reference cases prove the formulas on
/// hand-worked numbers; these prove they keep holding on inputs nobody thought of (zero visits, full capacity, a price
/// below cost, stacked changes…). The random seed is fixed, so a failure always reproduces: the message names the case.
/// </summary>
public class PropertyTests
{
    private const int Cases = 2000;

    private sealed class Gen(int seed)
    {
        private readonly Random random = new(seed);

        /// <summary>A decimal with at most two decimals, like money or quantities typed by an owner.</summary>
        public decimal Amount(decimal min, decimal max) =>
            Math.Round(min + (max - min) * (decimal)random.NextDouble(), 2);

        public int Int(int min, int maxInclusive) => random.Next(min, maxInclusive + 1);

        public bool Chance(double p) => random.NextDouble() < p;

        /// <summary>Three ordered values: pessimistic ≤ expected ≤ optimistic, as the API requires.</summary>
        public Estimate Estimate(decimal min, decimal max)
        {
            var values = new[] { Amount(min, max), Amount(min, max), Amount(min, max) }.Order().ToArray();
            return new Estimate(values[0], values[1], values[2]);
        }

        public Baseline Baseline() => new(
            VisitsPerMonth: Chance(0.05) ? 0m : Amount(0, 2_000),
            AveragePrice: Amount(5, 150),
            CostPerService: Amount(0, 40),
            StaffHoursPerMonth: Chance(0.05) ? 0m : Amount(0, 2_000),
            ServiceTimeHours: Amount(0.25m, 3),
            WagesPerMonth: Amount(0, 40_000),
            OtherFixedCostsPerMonth: Amount(0, 15_000),
            CashOnHand: Amount(-5_000, 50_000));

        public Change Change(int horizon) => Int(0, 2) switch
        {
            0 => new HireChange(Int(1, horizon), Amount(1, 200), Amount(0, 6_000),
                Estimate(0, 150), Estimate(0, 1), RampUpMonths: Int(1, 12)),
            1 => new PriceChange(Int(1, horizon), Amount(0, 200), Estimate(-50, 50)),
            _ => new MarketingChange(Int(1, horizon), Amount(0, 2_000), Estimate(0, 100)),
        };

        public ScenarioInput Input()
        {
            var horizon = Int(1, ScenarioEngine.MaxHorizonMonths);
            var changes = Enumerable.Range(0, Int(0, 5)).Select(_ => Change(horizon)).ToList();
            return new ScenarioInput(Baseline(), changes, horizon);
        }
    }

    private static void ForAll(Action<ScenarioInput, SimulationResult, int> property)
    {
        var gen = new Gen(seed: 20261201);
        for (var i = 0; i < Cases; i++)
        {
            var input = gen.Input();
            try
            {
                property(input, ScenarioEngine.Simulate(input), i);
            }
            catch (Exception e) when (e is not InvalidScenarioException)
            {
                throw new Xunit.Sdk.XunitException(
                    $"Property failed on random case #{i}: {Describe(input)}{Environment.NewLine}{e.Message}");
            }
        }
    }

    private static string Describe(ScenarioInput input) =>
        $"horizon {input.HorizonMonths}, baseline {input.Baseline}, changes [{string.Join("; ", input.Changes)}]";

    private static void AssertClose(decimal expected, decimal actual) =>
        Assert.True(Math.Abs(expected - actual) <= 0.000000000001m, $"Expected {expected}, got {actual}");

    private static IEnumerable<IReadOnlyList<MonthResult>> AllRuns(SimulationResult r) =>
        r.Cases.Select(c => c.Months).Prepend(r.Baseline);

    [Fact]
    public void Services_delivered_are_the_smaller_of_demand_and_capacity() => ForAll((_, r, _) =>
    {
        foreach (var m in AllRuns(r).SelectMany(x => x))
        {
            Assert.Equal(Math.Min(m.Demand, m.Capacity), m.ServicesDelivered);
            Assert.Equal(m.Demand - m.ServicesDelivered, m.UnservedDemand);
            Assert.Equal(m.Capacity - m.ServicesDelivered, m.UnusedCapacity);
            Assert.True(m.UnservedDemand >= 0 && m.UnusedCapacity >= 0);
            Assert.True(m.UnservedDemand == 0 || m.UnusedCapacity == 0, "cannot have unserved demand and idle staff at once");
            Assert.True(m.Utilisation is >= 0 and <= 1);
        }
    });

    [Fact]
    public void Capacity_is_the_team_hours_divided_by_service_time() => ForAll((input, r, _) =>
    {
        var b = input.Baseline;
        Assert.All(r.Baseline, m => Assert.Equal(b.StaffHoursPerMonth / b.ServiceTimeHours, m.Capacity));
        foreach (var c in r.Cases)
            foreach (var m in c.Months)
            {
                var hours = b.StaffHoursPerMonth + input.Changes.OfType<HireChange>().Where(h => h.IsActiveIn(m.Month)).Sum(h => h.HoursPerMonth);
                Assert.Equal(hours / b.ServiceTimeHours, m.Capacity);
            }
    });

    [Fact]
    public void Demand_is_never_negative_even_when_a_price_change_scares_customers_away() => ForAll((_, r, _) =>
        Assert.All(AllRuns(r).SelectMany(x => x), m => Assert.True(m.Demand >= 0)));

    [Fact]
    public void Money_adds_up_in_every_month() => ForAll((input, r, _) =>
    {
        foreach (var m in AllRuns(r).SelectMany(x => x))
        {
            Assert.Equal(m.ServicesDelivered * m.AveragePrice, m.Revenue);
            Assert.Equal(m.ServicesDelivered * input.Baseline.CostPerService, m.VariableCosts);
            Assert.Equal(m.Revenue - m.VariableCosts, m.Contribution);
            Assert.Equal(m.Contribution - m.FixedCosts, m.MonthlyResult);
        }
    });

    [Fact]
    public void Cash_carries_forward_and_every_month_below_zero_is_flagged() => ForAll((input, r, _) =>
    {
        foreach (var run in AllRuns(r))
        {
            var cash = input.Baseline.CashOnHand;
            foreach (var m in run)
            {
                cash += m.MonthlyResult;
                Assert.Equal(cash, m.CashAtEnd);
                Assert.Equal(cash < 0, m.CashShortfall);
            }
        }
        foreach (var c in r.Cases)
            Assert.Equal(c.Months.Where(m => m.CashAtEnd < 0).Select(m => m.Month), c.ShortfallMonths);
    });

    [Fact]
    public void The_driver_effects_add_up_to_the_total_difference() => ForAll((_, r, _) =>
    {
        foreach (var c in r.Cases)
        {
            var d = c.Drivers;
            var sumOfDifferences = c.Months.Zip(r.Baseline, (s, b) => s.MonthlyResult - b.MonthlyResult).Sum();
            Assert.Equal(d.ExtraVisitsContribution + d.PriceEffect + d.AddedWageCosts + d.MarketingCosts, d.TotalDifference);
            // Summed in a different order than the drivers, so the 28th significant digit may differ when capacity is a
            // repeating fraction (e.g. hours / 1.89). 10^-12 euro is far below a cent and far above that rounding.
            AssertClose(sumOfDifferences, d.TotalDifference);
            AssertClose(sumOfDifferences, d.CumulativeGap);
            Assert.Equal(d.CumulativeGap, c.CumulativeGapByMonth[^1]);
        }
    });

    [Fact]
    public void The_break_even_month_is_the_first_month_the_plan_catches_up() => ForAll((input, r, _) =>
    {
        var firstChange = input.Changes.Count == 0 ? (int?)null : input.Changes.Min(c => c.StartMonth);
        foreach (var c in r.Cases)
        {
            var expected = firstChange is null ? (int?)null : c.Months.Zip(r.Baseline)
                .Where(p => p.First.Month >= firstChange && p.First.MonthlyResult >= p.Second.MonthlyResult)
                .Select(p => (int?)p.First.Month).FirstOrDefault();
            Assert.Equal(expected, c.Drivers.BreakEvenMonth);
        }
    });

    [Fact]
    public void A_better_guess_never_gives_a_worse_result_in_any_month()
    {
        // Every estimate is "higher is better" (more customers, more of them new, more visits after a price change).
        // That only holds while each visit earns money, so this property uses prices above the cost per service.
        var gen = new Gen(seed: 7);
        for (var i = 0; i < Cases; i++)
        {
            var input = gen.Input();
            if (input.Changes.OfType<PriceChange>().Any(p => p.NewPrice <= input.Baseline.CostPerService)
                || input.Baseline.AveragePrice <= input.Baseline.CostPerService)
                continue;

            var r = ScenarioEngine.Simulate(input);
            var (p, e, o) = (r.For(Case.Pessimistic).Months, r.For(Case.Expected).Months, r.For(Case.Optimistic).Months);
            for (var m = 0; m < input.HorizonMonths; m++)
                Assert.True(p[m].MonthlyResult <= e[m].MonthlyResult && e[m].MonthlyResult <= o[m].MonthlyResult,
                    $"case #{i}, month {m + 1}: {p[m].MonthlyResult} / {e[m].MonthlyResult} / {o[m].MonthlyResult}; {Describe(input)}");
        }
    }

    [Fact]
    public void Without_changes_every_case_is_the_baseline() => ForAll((input, r, _) =>
    {
        if (input.Changes.Count > 0) return;
        foreach (var c in r.Cases)
        {
            Assert.Equal(r.Baseline, c.Months);
            Assert.Equal(0m, c.Drivers.TotalDifference);
            Assert.Null(c.Drivers.BreakEvenMonth);
        }
    });

    [Fact]
    public void Months_before_the_first_change_equal_the_baseline() => ForAll((input, r, _) =>
    {
        if (input.Changes.Count == 0) return;
        var first = input.Changes.Min(c => c.StartMonth);
        foreach (var c in r.Cases)
            Assert.Equal(r.Baseline.Take(first - 1), c.Months.Take(first - 1));
    });

    [Fact]
    public void A_shorter_period_is_exactly_the_start_of_the_full_run() => ForAll((input, r, i) =>
    {
        var months = 1 + i % input.HorizonMonths;
        var shorter = ScenarioEngine.Simulate(input.FirstMonths(months));
        Assert.Equal(r.Baseline.Take(months), shorter.Baseline);
        foreach (var c in r.Cases)
            Assert.Equal(c.Months.Take(months), shorter.For(c.Case).Months);
    });

    [Fact]
    public void The_same_input_always_gives_the_same_result() => ForAll((input, r, _) =>
    {
        var again = ScenarioEngine.Simulate(input);
        Assert.Equal(r.Baseline, again.Baseline);
        foreach (var c in r.Cases)
        {
            Assert.Equal(c.Months, again.For(c.Case).Months);
            Assert.Equal(c.Drivers, again.For(c.Case).Drivers);
        }
    });

    [Fact]
    public void Every_run_has_one_result_per_month_numbered_from_one() => ForAll((input, r, _) =>
    {
        Assert.Equal(3, r.Cases.Count);
        foreach (var run in AllRuns(r))
            Assert.Equal(Enumerable.Range(1, input.HorizonMonths), run.Select(m => m.Month));
    });
}
