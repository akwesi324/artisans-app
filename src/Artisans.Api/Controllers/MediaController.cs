using Artisans.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Artisans.Api.Controllers;

/// <summary>Serves public work-photo images. ID documents are never served here (SR-7).</summary>
[ApiController]
[Route("media")]
public class MediaController(IFileStorage storage) : ControllerBase
{
    [HttpGet("{**key}")]
    public IActionResult Get(string key)
    {
        var stream = storage.OpenPublic(key);
        if (stream is null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=604800";
        return File(stream, "image/jpeg");
    }
}
