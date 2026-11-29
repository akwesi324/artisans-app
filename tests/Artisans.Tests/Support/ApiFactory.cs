using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Artisans.Tests.Support;

/// <summary>Spins up the real API against a throwaway SQLite file database, seeded as in Development.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"artisans-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Provider"] = "Sqlite",
            ["ConnectionStrings:Sqlite"] = $"Data Source={_dbPath}",
            ["Jwt:Key"] = "integration-test-signing-key-at-least-32-chars",
            ["Otp:DevEchoCode"] = "true",
            ["Otp:RequestCooldownSeconds"] = "0"
        }));
    }

    /// <summary>Complete the OTP flow and return an authenticated client plus the token payload.</summary>
    public async Task<(HttpClient Client, JsonElement Auth)> SignInAsync(string phone, string role = "customer")
    {
        var client = CreateClient();
        var req = await client.PostAsJsonAsync("/api/auth/request-otp", new { phone, role, acceptPrivacyPolicy = true });
        req.EnsureSuccessStatusCode();
        var devCode = (await req.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("devCode").GetString();

        var verify = await client.PostAsJsonAsync("/api/auth/verify-otp", new { phone, code = devCode });
        verify.EnsureSuccessStatusCode();
        var auth = await verify.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth.GetProperty("token").GetString());
        return (client, auth);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { /* best effort */ }
    }
}
