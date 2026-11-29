using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Artisans.Tests.Support;
using Xunit;

namespace Artisans.Tests;

public class ApiIntegrationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public ApiIntegrationTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Health_Returns_Ok()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/health");
        res.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Customer_Can_Sign_In_And_Is_Customer()
    {
        var (_, auth) = await _factory.SignInAsync("+233209000001", "customer");
        Assert.Equal("Customer", auth.GetProperty("role").GetString());
        Assert.True(auth.GetProperty("userId").GetString()!.Length > 0);
    }

    [Fact]
    public async Task Search_Returns_Seeded_Plumbers()
    {
        var client = _factory.CreateClient();
        var res = await client.GetFromJsonAsync<JsonElement>("/api/artisans?trade=plumber");
        Assert.True(res.GetProperty("total").GetInt32() >= 1);
    }

    [Fact]
    public async Task Search_SortedByDistance_IsAscending()
    {
        var client = _factory.CreateClient();
        // Origin near the seeded Accra cluster.
        var res = await client.GetFromJsonAsync<JsonElement>("/api/artisans?lat=5.5560&lng=-0.1820&sort=distance");
        var items = res.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("distanceKm").GetDouble()).ToList();
        var sorted = items.OrderBy(x => x).ToList();
        Assert.Equal(sorted, items);
    }

    [Fact]
    public async Task Review_Without_Contact_Is_Forbidden()
    {
        var (client, _) = await _factory.SignInAsync("+233209000002", "customer");
        var search = await client.GetFromJsonAsync<JsonElement>("/api/artisans?trade=plumber");
        var artisanId = search.GetProperty("items")[0].GetProperty("id").GetString();

        var res = await client.PostAsJsonAsync($"/api/artisans/{artisanId}/reviews", new { rating = 5, comment = "Great" });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Contact_Then_Review_Succeeds_And_Updates_Rating()
    {
        var (client, _) = await _factory.SignInAsync("+233209000003", "customer");
        var search = await client.GetFromJsonAsync<JsonElement>("/api/artisans?trade=electrician");
        var artisanId = search.GetProperty("items")[0].GetProperty("id").GetString();

        var contact = await client.PostAsJsonAsync($"/api/artisans/{artisanId}/contact", new { type = "WhatsApp" });
        contact.EnsureSuccessStatusCode();

        var review = await client.PostAsJsonAsync($"/api/artisans/{artisanId}/reviews", new { rating = 4, comment = "Good" });
        review.EnsureSuccessStatusCode();

        // A second review from the same customer is rejected (SR-21).
        var again = await client.PostAsJsonAsync($"/api/artisans/{artisanId}/reviews", new { rating = 1, comment = "dup" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Admin_Endpoints_Require_Admin_Role()
    {
        var (customer, _) = await _factory.SignInAsync("+233209000004", "customer");
        var forbidden = await customer.GetAsync("/api/admin/metrics");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // The seeded admin can read metrics.
        var (admin, auth) = await _factory.SignInAsync("+233200000000", "customer");
        Assert.Equal("Admin", auth.GetProperty("role").GetString());
        var ok = await admin.GetAsync("/api/admin/metrics");
        ok.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Verification_Flow_Makes_Artisan_Searchable()
    {
        // A brand-new artisan signs up and builds a profile.
        var (artisan, _) = await _factory.SignInAsync("+233209000010", "artisan");
        var trades = await artisan.GetFromJsonAsync<JsonElement>("/api/trades");
        var tradeId = trades[0].GetProperty("id").GetString();
        var areas = await artisan.GetFromJsonAsync<JsonElement>("/api/areas");
        var areaId = areas[0].GetProperty("id").GetString();

        var upsert = await artisan.PutAsJsonAsync("/api/me/artisan", new
        {
            displayName = "Test Carpenter",
            tradeId,
            serviceAreaId = areaId,
            bio = "Test",
            yearsExperience = 3,
            whatsAppNumber = "+233209000010",
            latitude = 5.56,
            longitude = -0.18
        });
        upsert.EnsureSuccessStatusCode();
        var profileId = (await upsert.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

        // Not approved yet, so the public detail endpoint must hide it (SR-10).
        var detail = await artisan.GetAsync($"/api/artisans/{profileId}");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

        // Admin approves it directly (ID upload is covered separately; approval is the gate under test).
        var (admin, _) = await _factory.SignInAsync("+233200000000", "customer");
        var approve = await admin.PostAsync($"/api/admin/artisans/{profileId}/approve", null);
        approve.EnsureSuccessStatusCode();

        var after = await admin.GetAsync($"/api/artisans/{profileId}");
        after.EnsureSuccessStatusCode();
    }
}
