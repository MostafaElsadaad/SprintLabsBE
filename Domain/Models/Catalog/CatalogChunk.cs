namespace Domain.Models.Catalog;

public sealed class CatalogChunk
{
    public Guid PublicationId { get; set; }
    public int Index { get; set; }
    public string ChunkJson { get; set; } = ""; public string ChunkSha256 { get; set; } = "";
}
