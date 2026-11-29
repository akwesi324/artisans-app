using Artisans.Api.Data;
using Artisans.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Artisans.Tests.Support;

public sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    public void Advance(TimeSpan by) => UtcNow += by;
}

public sealed class CapturingOtpSender : IOtpSender
{
    public string? LastPhone { get; private set; }
    public string? LastCode { get; private set; }

    public Task SendAsync(string phone, string code, CancellationToken ct = default)
    {
        LastPhone = phone; LastCode = code;
        return Task.CompletedTask;
    }
}

/// <summary>A fresh in-memory SQLite database with the schema created. Dispose closes the connection.</summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    public AppDbContext Context { get; }

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        Context = new AppDbContext(options);
        Context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
