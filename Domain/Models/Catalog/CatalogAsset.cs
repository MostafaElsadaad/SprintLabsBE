namespace Domain.Models.Catalog;

public sealed class CatalogAsset
{
    public Guid ImageId { get; set; }
    public string Sha256 { get; set; } = ""; public byte[] PngBytes { get; set; } = Array.Empty<byte>();
}
