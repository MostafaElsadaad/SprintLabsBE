namespace Shared.Catalog;

public sealed record CatalogChunkRequest { public string ChunkJson { get; init; } = ""; public string ChunkSha256 { get; init; } = ""; }
