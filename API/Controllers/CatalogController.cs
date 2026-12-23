using API.Authentication;

using Asp.Versioning;

using Domain.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Shared.Catalog;
namespace API.Controllers;

[ApiController, ApiVersionNeutral, AllowAnonymous, CatalogKey, Route("internal/catalog"), RequestSizeLimit(16 * 1024 * 1024)]
public sealed class CatalogController(ICatalogPublicationService catalog) : ControllerBase
{
    [HttpPost("releases")] public async Task<IActionResult> Create(CatalogReleaseRequest request, CancellationToken ct) => Ok(await catalog.CreateAsync(request, ct));
    [HttpPut("releases/{id:guid}/chunks/{index:int}")] public async Task<IActionResult> Chunk(Guid id, int index, CatalogChunkRequest request, CancellationToken ct) => Ok(await catalog.ChunkAsync(id, index, request, ct));
    [HttpPost("releases/{id:guid}/finalize")] public async Task<IActionResult> Finalize(Guid id, CancellationToken ct) => Ok(await catalog.FinalizeAsync(id, ct));
    [HttpPost("releases/{id:guid}/activate")] public async Task<IActionResult> Activate(Guid id, CancellationToken ct) => Ok(await catalog.ActivateAsync(id, ct));
    [HttpGet("releases/{id:guid}")] public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(await catalog.GetAsync(id, ct));
    [HttpGet("contexts/{id:guid}")] public async Task<IActionResult> Context(Guid id, CancellationToken ct) => Ok(await catalog.ContextAsync(id, ct));
    [HttpPost("inventory")] public async Task<IActionResult> Inventory(CatalogInventoryRequest request, CancellationToken ct) => Ok(await catalog.InventoryAsync(request, ct));
}
