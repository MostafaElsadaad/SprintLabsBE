using Asp.Versioning;

using Domain.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace API.Controllers;

[ApiController, ApiVersionNeutral, AllowAnonymous, Route("media/catalog/questions")]
public sealed class CatalogMediaController(ICatalogPublicationService catalog) : ControllerBase
{
    [HttpGet("{id:guid}.png")]
    public async Task<IActionResult> Image(Guid id, CancellationToken ct)
    {
        var bytes = await catalog.AssetAsync(id, ct); if (bytes == null) return NotFound();
        Response.Headers.CacheControl = "public,max-age=31536000,immutable"; return File(bytes, "image/png");
    }
}
