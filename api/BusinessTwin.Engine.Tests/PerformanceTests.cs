using System.Diagnostics;

namespace BusinessTwin.Engine.Tests;

/// <summary>
/// Time budgets for the engine. The live preview recalculates while the owner types, so a run must stay far below
/// what a person notices (~100 ms). The budgets are generous (CI machines are slow and shared) but still about 10×
/// below that, so an accidental O(n²) loop or a hidden allocation storm fails here before an owner feels it.
/// </summary>
public class PerformanceTests
{
    private static readonly Baseline Salon = new(400m, 40m, 5m, 480m, 1.25m, 8_000m, 3_000m, 2_000m);

    /// <summary>The largest plan the API accepts: 36 months, 10 changes of every type.</summary>
    private static ScenarioInput Largest()
    {
        var changes = new List<Change>();
        for (var i = 0; i < 10; i++)
            changes.Add((i % 3) switch
            {
                0 => new HireChange(1 + i, 120m, 3_500m, new Estimate(40m, 60m, 80m), new Estimate(0.2m, 0.4m, 0.6m), RampUpMonths: 6),
                1 => new PriceChange(1 + i, 45m + i, new Estimate(-10m, -5m, 0m)),
                _ => new MarketingChange(1 + i, 400m, new Estimate(5m, 10m, 20m)),
            });
        return new ScenarioInput(Salon, changes, ScenarioEngine.MaxHorizonMonths);
    }

    [Fact]
    public void The_largest_plan_runs_well_within_the_live_preview_budget()
    {
        var input = Largest();
        for (var i = 0; i < 20; i++) ScenarioEngine.Simulate(input); // warm up the JIT

        const int runs = 200;
        var times = new double[runs];
        for (var i = 0; i < runs; i++)
        {
            var started = Stopwatch.GetTimestamp();
            ScenarioEngine.Simulate(input);
            times[i] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }
        Array.Sort(times);
        var median = times[runs / 2];
        var p95 = times[(int)(runs * 0.95)];

        Assert.True(median < 5, $"median {median:0.00} ms (budget 5 ms)");
        Assert.True(p95 < 10, $"p95 {p95:0.00} ms (budget 10 ms)");
    }

    [Fact]
    public void Run_time_grows_linearly_with_the_horizon()
    {
        // 36 months must cost about 3× 12 months, not 9× (which would mean every month re-runs the months before it).
        static double Time(int horizon)
        {
            var input = Largest() with { HorizonMonths = horizon, Changes = [] };
            var changes = Largest().Changes.Select(c => c switch
            {
                HireChange h => h with { StartMonth = 1 },
                PriceChange p => p with { StartMonth = 1 },
                MarketingChange m => m with { StartMonth = 1 },
                _ => c,
            }).ToList();
            input = input with { Changes = changes };
            for (var i = 0; i < 50; i++) ScenarioEngine.Simulate(input);
            var started = Stopwatch.GetTimestamp();
            for (var i = 0; i < 300; i++) ScenarioEngine.Simulate(input);
            return Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }

        var ratio = Time(36) / Time(12);
        Assert.True(ratio < 6, $"36 months took {ratio:0.0}× as long as 12 months (linear ≈ 3×, budget 6×)");
    }
}
