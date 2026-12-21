using Microsoft.EntityFrameworkCore;

namespace Artisans.Api.Data;

/// <summary>Brings the database schema up to date at startup, then seeds reference and demo data.</summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync();
        else
            await db.Database.EnsureCreatedAsync();

        await DbSeeder.SeedAsync(scope.ServiceProvider, app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Demo:ViewOnly"));
    }
}
