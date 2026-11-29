using Artisans.Api.Data;
using Artisans.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Artisans.Api.Controllers;

/// <summary>Public read-only lists of trades and service areas for the app's pickers.</summary>
[ApiController]
[Route("api")]
public class CatalogController(AppDbContext db) : ControllerBase
{
    [HttpGet("trades")]
    public async Task<IActionResult> Trades(CancellationToken ct)
    {
        var trades = await db.Trades.Where(t => t.Active).OrderBy(t => t.Name).ToListAsync(ct);
        return Ok(trades.Select(Mapper.Trade));
    }

    [HttpGet("areas")]
    public async Task<IActionResult> Areas(CancellationToken ct)
    {
        var areas = await db.ServiceAreas.Where(a => a.Active).OrderBy(a => a.Name).ToListAsync(ct);
        return Ok(areas.Select(Mapper.Area));
    }
}
