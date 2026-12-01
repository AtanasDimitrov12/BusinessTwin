using System.Net.Http.Json;
using System.Text.Json;

namespace BusinessTwin.Api.Tests;

/// <summary>Fictional salon data and small helpers shared by the API tests.</summary>
public static class TestData
{
    public static string NewEmail() => $"{Guid.NewGuid():N}@example.test";

    /// <summary>
    /// Reference salon (worked by hand): 400 visits × €38 = €15,200 sales; 400 × €5 = €2,000 cost of services;
    /// contribution €13,200; fixed €9,600 + €2,500 = €12,100; monthly result €1,100; capacity 480 / 1 h = 480 visits.
    /// </summary>
    public static object Baseline(string cashOnHand = "2000", int? version = null) => new
    {
        visitsPerMonth = "400", averagePrice = "38", costPerService = "5", staffHoursPerMonth = "480",
        serviceTimeHours = "1", wagesPerMonth = "9600", otherFixedCostsPerMonth = "2500", cashOnHand,
        sources = new Dictionary<string, string>(), version,
    };

    public static object Hire(int startMonth = 1) => new
    {
        type = "hire", startMonth, hoursPerMonth = "120", employerCostPerMonth = "3500", rampUpMonths = 3,
        customersPerMonth = new { pessimistic = "60", expected = "80", optimistic = "95" },
        newCustomerSharePercent = new { pessimistic = "20", expected = "35", optimistic = "50" },
    };

    public static object Marketing(int startMonth = 1) => new
    {
        type = "marketing", startMonth, costPerMonth = "300",
        newCustomersPerMonth = new { pessimistic = "5", expected = "10", optimistic = "15" },
    };

    public static object Plan(string name = "Hire a fifth stylist", int horizonMonths = 12, object[]? changes = null, int? version = null) => new
    {
        name, horizonMonths, status = "saved", version, changes = changes ?? [Hire()],
    };

    public static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>A signed-in owner with a business and the reference baseline.</summary>
    public static async Task<HttpClient> OwnerWithBaselineAsync(ApiFactory api, string? email = null)
    {
        var client = await api.SignedInClientAsync(email ?? NewEmail());
        await Json(await client.PutAsJsonAsync("/api/business", new { name = "Salon Test (fictional)", staffCount = 4 }));
        await Json(await client.PutAsJsonAsync("/api/baseline", Baseline()));
        return client;
    }

    /// <summary>Reads a decimal sent as a JSON string, and fails if money ever arrives as a JSON number.</summary>
    public static decimal Money(JsonElement value)
    {
        Assert.Equal(JsonValueKind.String, value.ValueKind);
        return decimal.Parse(value.GetString()!, System.Globalization.CultureInfo.InvariantCulture);
    }
}
