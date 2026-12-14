using Shared.Catalog;
namespace Domain.Services;

public interface ICatalogPublicationService
{
    void Authenticate(string? key);
    Task<CatalogReceipt> CreateAsync(CatalogReleaseRequest request, CancellationToken ct);
    Task<CatalogReceipt> ChunkAsync(Guid id, int index, CatalogChunkRequest request, CancellationToken ct);
    Task<CatalogReceipt> FinalizeAsync(Guid id, CancellationToken ct);
    Task<CatalogReceipt> ActivateAsync(Guid id, CancellationToken ct);
    Task<CatalogReceipt> GetAsync(Guid id, CancellationToken ct);
    Task<CatalogContextReceipt> ContextAsync(Guid id, CancellationToken ct);
    Task<CatalogInventoryResponse> InventoryAsync(CatalogInventoryRequest request, CancellationToken ct);
    Task<byte[]?> AssetAsync(Guid id, CancellationToken ct);
}
