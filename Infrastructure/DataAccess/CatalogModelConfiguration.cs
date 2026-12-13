using Domain.Models.Catalog;

using Microsoft.EntityFrameworkCore;
namespace Infrastructure.DataAccess;

internal static class CatalogModelConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<CatalogRelease>(e => { e.HasKey(x => x.PublicationId); e.Property(x => x.ManifestJson).HasColumnType("longtext"); e.Property(x => x.DataReceiptJson).HasColumnType("longtext"); e.Property(x => x.ManifestSha256).HasMaxLength(64); e.Property(x => x.Environment).HasMaxLength(40); e.Property(x => x.Status).HasMaxLength(16); e.HasIndex(x => x.ContextId); });
        b.Entity<CatalogChunk>(e => { e.HasKey(x => new { x.PublicationId, x.Index }); e.Property(x => x.ChunkJson).HasColumnType("longtext"); e.Property(x => x.ChunkSha256).HasMaxLength(64); e.HasOne<CatalogRelease>().WithMany().HasForeignKey(x => x.PublicationId).OnDelete(DeleteBehavior.Restrict); });
        b.Entity<CatalogQuestion>(e => { e.HasKey(x => x.QuestionId); e.Property(x => x.SourceJson).HasColumnType("longtext"); e.Property(x => x.SourceSha256).HasMaxLength(64); e.HasIndex(x => new { x.ContextId, x.Active }); e.HasOne<Domain.Models.QuestionData.Question>().WithOne().HasForeignKey<CatalogQuestion>(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict); });
        b.Entity<CatalogAsset>(e => { e.HasKey(x => x.ImageId); e.Property(x => x.Sha256).HasMaxLength(64); e.Property(x => x.PngBytes).HasColumnType("longblob"); });
        b.Entity<CatalogTaxonomyNode>(e => { e.HasKey(x => new { x.Kind, x.Id }); e.Property(x => x.Kind).HasMaxLength(16); e.Property(x => x.IdentityJson).HasColumnType("longtext"); e.Property(x => x.Description).HasColumnType("longtext"); e.HasIndex(x => x.ContextId); });
        b.Entity<CatalogContext>(e => { e.HasKey(x => x.ContextId); e.Property(x => x.Generation).IsConcurrencyToken(); });
        b.Entity<CatalogRetirement>(e => { e.HasKey(x => x.QuestionId); e.HasIndex(x => x.ContextId); e.HasOne<Domain.Models.QuestionData.Question>().WithOne().HasForeignKey<CatalogRetirement>(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict); });
    }
}
