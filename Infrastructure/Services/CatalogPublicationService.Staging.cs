using System.Text.Json;

using Domain.Models.Catalog;

using Microsoft.EntityFrameworkCore;

using Shared.Catalog;

using static Infrastructure.Services.CatalogValidation;

namespace Infrastructure.Services;

public sealed partial class CatalogPublicationService
{
    public Task<CatalogReceipt> ChunkAsync(Guid id, int index, CatalogChunkRequest request, CancellationToken ct)
    {
        Require(index >= 0); Digest(request.ChunkJson, request.ChunkSha256); var chunk = Parse(request.ChunkJson);
        return Transaction(async () =>
        {
            var release = await Find(id, ct); var prior = await db.Set<CatalogChunk>().SingleOrDefaultAsync(x => x.PublicationId == id && x.Index == index, ct);
            if (prior != null) { if (prior.ChunkJson != request.ChunkJson || prior.ChunkSha256 != request.ChunkSha256) throw Conflict("Chunk index already contains different content."); return await Receipt(release, ct); }
            if (release.Status != "staging") throw Conflict("The finalized release cannot accept new chunks.");
            var m = Parse(release.ManifestJson); ValidateChunk(chunk, m);
            var chunks = await db.Set<CatalogChunk>().Where(x => x.PublicationId == id).Select(x => x.ChunkJson).ToListAsync(ct);
            var all = chunks.Select(ParseChunk).Append(chunk).ToList(); Collect(all, "questions", "questionId", "sourceJson"); Collect(all, "assets", "imageId", "pngBase64");
            db.Add(new CatalogChunk { PublicationId = id, Index = index, ChunkJson = request.ChunkJson, ChunkSha256 = request.ChunkSha256 }); await db.SaveChangesAsync(ct); return await Receipt(release, ct);
        }, ct);
    }
    private static JsonElement ParseChunk(string raw) => Parse(raw);
    private static Dictionary<Guid, string> Collect(IEnumerable<JsonElement> chunks, string field, string key, string content)
    {
        var map = new Dictionary<Guid, string>(); foreach (var item in chunks.SelectMany(c => Array(c, field))) { var id = Id(item, key); var raw = Text(item, content); if (map.TryGetValue(id, out var previous) && previous != raw) throw Conflict("Repeated item has conflicting content."); map[id] = raw; }
        return map;
    }
    private static void ValidateChunk(JsonElement chunk, JsonElement manifest)
    {
        var questions = Array(chunk, "questions"); var assets = Array(chunk, "assets"); Require(questions.Count <= 25 && assets.Count <= 5000);
        var expected = Array(manifest, "questions").ToDictionary(x => Id(x, "questionId")); var images = Array(manifest, "assets").ToDictionary(x => Id(x, "imageId"));
        foreach (var q in questions) { var id = Id(q, "questionId"); Require(expected.ContainsKey(id), "Unexpected question UUID."); var source = Text(q, "sourceJson"); Digest(source, Text(expected[id], "sourceSha256")); Source(source, id, manifest); }
        foreach (var a in assets) { var id = Id(a, "imageId"); Require(images.ContainsKey(id), "Unexpected image UUID."); Png(Text(a, "pngBase64"), images[id]); }
    }
    public Task<CatalogReceipt> FinalizeAsync(Guid id, CancellationToken ct) => Transaction(async () =>
    {
        var release = await Find(id, ct); if (release.Status != "staging") return await Receipt(release, ct);
        var m = Parse(release.ManifestJson); var raw = await db.Set<CatalogChunk>().Where(x => x.PublicationId == id).OrderBy(x => x.Index).Select(x => x.ChunkJson).ToListAsync(ct); var chunks = raw.Select(ParseChunk).ToList(); foreach (var c in chunks) ValidateChunk(c, m);
        var questions = Collect(chunks, "questions", "questionId", "sourceJson"); var assets = Collect(chunks, "assets", "imageId", "pngBase64");
        Require(questions.Count == Array(m, "questions").Count && assets.Count == Array(m, "assets").Count, "All manifest questions and assets must be received before finalization.");
        foreach (var a in Array(m, "assets"))
        {
            var imageId = Id(a, "imageId"); var png = Png(assets[imageId], a); var existing = await db.Set<CatalogAsset>().SingleOrDefaultAsync(x => x.ImageId == imageId, ct);
            if (existing != null) { if (existing.Sha256 != Text(a, "sha256") || !existing.PngBytes.SequenceEqual(png)) throw Conflict("Image UUID already contains different immutable bytes."); }
            else db.Add(new CatalogAsset { ImageId = imageId, Sha256 = Text(a, "sha256"), PngBytes = png });
        }
        await Taxonomy(m, ct);
        var nativeService = new QuestionDataService(db);
        foreach (var item in Array(m, "questions"))
        {
            var qid = Id(item, "questionId"); var source = questions[qid]; var hash = Text(item, "sourceSha256"); var q = Source(source, qid, m); var existing = await db.Set<CatalogQuestion>().SingleOrDefaultAsync(x => x.QuestionId == qid, ct);
            if (existing != null && (existing.SourceSha256 != hash || existing.SourceJson != source || existing.ContextId != release.ContextId)) throw Conflict();
            if (await ChildConflict(q, ct)) throw Conflict("A stable answer identifier belongs to another question.");
            await nativeService.PublishCoreAsync(QuestionDataValidation.Question(q), ct);
            if (existing == null) db.Add(new CatalogQuestion { QuestionId = qid, ContextId = release.ContextId, SourceJson = source, SourceSha256 = hash });
        }
        release.Status = "staged"; await db.SaveChangesAsync(ct); return await Receipt(release, ct);
    }, ct);
}
