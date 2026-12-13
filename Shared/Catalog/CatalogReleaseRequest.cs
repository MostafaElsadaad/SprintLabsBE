namespace Shared.Catalog;

public sealed record CatalogReleaseRequest { public string ManifestJson { get; init; } = ""; public string ManifestSha256 { get; init; } = ""; }
