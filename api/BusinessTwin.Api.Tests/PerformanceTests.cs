using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using static BusinessTwin.Api.Tests.TestData;

namespace BusinessTwin.Api.Tests;

/// <summary>
/// Response-time budgets for the endpoints an owner waits on, measured through the whole API pipeline in memory
/// (auth, session lookup, validation, database, engine, JSON). Network and hosting are not included: the k6 load test in
/// CI (perf/load-test.js) measures those against the running stack. Budgets are generous for shared CI machines.
/// </summary>
public class PerformanceTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static object LargestPreview() => new
    {
        horizonMonths = 36,
        changes = Enumerable.Range(0, 10).Select(i => i % 2 == 0 ? Hire(1 + i) : Marketing(1 + i)).ToArray(),
    };

    private static async Task<double[]> Measure(int count, Func<Task<HttpResponseMessage>> call)
    {
        var times = new double[count];
        for (var i = 0; i < count; i++)
        {
            var started = Stopwatch.GetTimestamp();
            var response = await call();
            times[i] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        Array.Sort(times);
        return times;
    }

    private static double P95(double[] sorted) => sorted[(int)(sorted.Length * 0.95)];

    [Fact]
    public async Task The_live_preview_of_the_largest_plan_answers_quickly()
    {
        var client = await OwnerWithBaselineAsync(api);
        var body = LargestPreview();
        await Measure(10, () => client.PostAsJsonAsync("/api/scenarios/simulate", body)); // warm up

        var times = await Measure(50, () => client.PostAsJsonAsync("/api/scenarios/simulate", body));

        Assert.True(P95(times) < 150, $"simulate p95 {P95(times):0.0} ms (budget 150 ms)");
    }

    [PostgresFact]
    public async Task Twenty_owners_previewing_at_once_are_all_answered_in_time()
    {
        var owners = new List<HttpClient>();
        for (var i = 0; i < 20; i++) owners.Add(await OwnerWithBaselineAsync(api));
        var body = LargestPreview();
        await Task.WhenAll(owners.Select(o => o.PostAsJsonAsync("/api/scenarios/simulate", body))); // warm up

        var started = Stopwatch.GetTimestamp();
        var responses = await Task.WhenAll(owners.SelectMany(o => Enumerable.Range(0, 5).Select(_ => o.PostAsJsonAsync("/api/scenarios/simulate", body))));
        var total = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        var failed = responses.Where(r => r.StatusCode != HttpStatusCode.OK).ToList();
        Assert.True(failed.Count == 0,
            $"{failed.Count} of 100 failed, first: {(failed.Count > 0 ? $"{(int)failed[0].StatusCode} {await failed[0].Content.ReadAsStringAsync()}" : "")}");
        Assert.True(total < 5_000, $"100 concurrent previews took {total:0} ms (budget 5 s)");
    }

    [Fact]
    public async Task Pages_that_load_on_every_visit_answer_quickly()
    {
        var client = await OwnerWithBaselineAsync(api);
        var plan = await Json(await client.PostAsJsonAsync("/api/scenarios", Plan(horizonMonths: 36, changes: [Hire(), Marketing(6)])));
        var id = plan.GetProperty("id").GetString();
        foreach (var path in new[] { "/api/auth/manage/info", "/api/baseline/summary", "/api/scenarios", $"/api/scenarios/{id}/results" })
        {
            await Measure(5, () => client.GetAsync(path)); // warm up
            var times = await Measure(30, () => client.GetAsync(path));
            Assert.True(P95(times) < 100, $"{path} p95 {P95(times):0.0} ms (budget 100 ms)");
        }
    }
}
