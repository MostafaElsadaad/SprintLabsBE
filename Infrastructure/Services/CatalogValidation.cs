using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Domain.Models.QuestionData;

using Shared.Requests.QuestionData;

namespace Infrastructure.Services;

internal static class CatalogValidation
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = false };
    internal static string Hash(string raw) => Hash(Encoding.UTF8.GetBytes(raw));
    internal static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    internal static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition, string message = "Invalid catalog content.") { if (!condition) throw QuestionDataService.Error(message); }
    internal static JsonElement Parse(string raw, int limit = 8 * 1024 * 1024)
    {
        Require(raw != null && Encoding.UTF8.GetByteCount(raw) <= limit, "Catalog JSON exceeds the allowed size.");
        try { using var doc = JsonDocument.Parse(raw!); NoDuplicates(doc.RootElement); return doc.RootElement.Clone(); }
        catch (JsonException) { throw QuestionDataService.Error("Malformed catalog JSON."); }
    }
    private static void NoDuplicates(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object) { var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var p in value.EnumerateObject()) { Require(keys.Add(p.Name), "Duplicate JSON property."); NoDuplicates(p.Value); } }
        else if (value.ValueKind == JsonValueKind.Array) foreach (var x in value.EnumerateArray()) NoDuplicates(x);
    }
    internal static JsonElement Property(JsonElement v, string name) { Require(v.ValueKind == JsonValueKind.Object && v.TryGetProperty(name, out _), "Missing catalog field: " + name); return v.GetProperty(name); }
    internal static string Text(JsonElement v, string name) { var x = Property(v, name); Require(x.ValueKind == JsonValueKind.String, "Invalid catalog text: " + name); return x.GetString()!; }
    internal static Guid Id(JsonElement v, string name) { var s = Text(v, name); Require(Guid.TryParseExact(s, "D", out var id) && id != Guid.Empty && s == id.ToString(), "A canonical nonempty UUID is required: " + name); return id; }
    internal static long Number(JsonElement v, string name) { var x = Property(v, name); Require(x.ValueKind == JsonValueKind.Number && x.TryGetInt64(out _), "An integer is required: " + name); return x.GetInt64(); }
    internal static List<JsonElement> Array(JsonElement v, string name) { var x = Property(v, name); Require(x.ValueKind == JsonValueKind.Array, "A catalog array is required: " + name); return x.EnumerateArray().ToList(); }
    internal static void Sha(string hash) => Require(hash != null && hash.Length == 64 && hash.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'), "Lowercase SHA256 is required.");
    internal static void Digest(string raw, string hash) { Sha(hash); Require(Hash(raw) == hash, "Catalog digest mismatch."); }
    internal static JsonElement Manifest(string raw, string hash, string environment)
    {
        Require(raw != null && Encoding.UTF8.GetByteCount(raw) <= 8 * 1024 * 1024); Digest(raw, hash); var m = Parse(raw); Require(Number(m, "schemaVersion") == 1, "Unsupported catalog schema."); Id(m, "publicationId"); var contextId = Id(m, "contextId"); Require(Text(m, "environment") == environment, "Wrong catalog environment."); Require(Number(m, "expectedGeneration") >= 0);
        var questions = Array(m, "questions"); Require(questions.Count is >= 1 and <= 5000); Unique(questions, "questionId");
        var predecessors = new HashSet<Guid>(); var ids = questions.Select(x => Id(x, "questionId")).ToHashSet();
        foreach (var q in questions) { Sha(Text(q, "sourceSha256")); if (q.TryGetProperty("replacesQuestionId", out var r) && r.ValueKind != JsonValueKind.Null) { var old = Id(q, "replacesQuestionId"); Require(!ids.Contains(old) && predecessors.Add(old), "Invalid revision predecessor."); } }
        var taxonomy = Property(m, "taxonomy"); var c = Property(taxonomy, "context"); Require(Id(c, "contextId") == contextId);
        foreach (var key in new[] { "curriculumId", "gradeId", "languageId", "subjectId", "termId" }) Id(c, key);
        foreach (var key in new[] { "curriculum", "language", "subject" }) QuestionDataValidation.Text(Text(c, key), 120);
        Require(Number(c, "grade") > 0 && Number(c, "term") >= 0);
        var units = Array(taxonomy, "units"); Unique(units, "unitId"); var lessons = Array(taxonomy, "lessons"); Unique(lessons, "lessonId"); var skills = Array(taxonomy, "skills"); Unique(skills, "skillClusterId");
        foreach (var u in units) { Require(Number(u, "number") > 0); QuestionDataValidation.Text(Text(u, "title"), 4000); }
        foreach (var l in lessons) { Require(units.Any(u => Id(u, "unitId") == Id(l, "unitId")) && Number(l, "number") > 0); QuestionDataValidation.Text(Text(l, "title"), 4000); }
        foreach (var s in skills) { Require(lessons.Any(l => Id(l, "lessonId") == Id(s, "lessonId")) && Number(s, "position") >= 0); QuestionDataValidation.Text(Text(s, "name"), 4000); }
        var assets = Array(m, "assets"); Unique(assets, "imageId"); Require(assets.Count <= 5000);
        foreach (var a in assets) { Sha(Text(a, "sha256")); Require(Number(a, "length") is > 0 and <= 5 * 1024 * 1024 && Text(a, "contentType") == "image/png"); }
        return m;
    }
    private static void Unique(List<JsonElement> values, string key) => Require(values.Select(x => Id(x, key)).Distinct().Count() == values.Count, "Duplicate catalog UUID.");
    internal static QuestionDataRequest Source(string raw, Guid id, JsonElement? manifest = null)
    {
        var source = Parse(raw); if (source.TryGetProperty("imageId", out var imageValue) && imageValue.ValueKind != JsonValueKind.Null) Id(source, "imageId"); Require(Id(source, "questionId") == id, "Source question UUID mismatch.");
        QuestionDataRequest q;
        try { q = JsonSerializer.Deserialize<QuestionDataRequest>(raw, Json)!; QuestionDataValidation.Question(q); }
        catch (JsonException) { throw QuestionDataService.Error("Invalid typed source question."); }
        foreach (var key in new[] { "curriculumId", "gradeId", "languageId", "subjectId", "termId", "unitId", "lessonId", "Skill_Cluster_ID" }) Id(source, key);
        Require(source.TryGetProperty("timerSeconds", out _), "Explicit timerSeconds is required.");
        if (manifest is JsonElement m)
        {
            var t = Property(m, "taxonomy"); var c = Property(t, "context");
            foreach (var key in new[] { "curriculumId", "gradeId", "languageId", "subjectId", "termId" }) Require(Id(source, key) == Id(c, key), "Question taxonomy ownership mismatch.");
            foreach (var key in new[] { "curriculum", "language", "subject" }) Require(Text(source, key) == Text(c, key), "Question context mismatch.");
            foreach (var key in new[] { "grade", "term" }) Require(Number(source, key) == Number(c, key), "Question context mismatch.");
            var units = Array(t, "units"); var lessons = Array(t, "lessons"); var skills = Array(t, "skills");
            Require(units.Any(u => Id(u, "unitId") == Id(source, "unitId") && Number(u, "number") == q.Unit), "Question unit mismatch.");
            Require(lessons.Any(l => Id(l, "lessonId") == Id(source, "lessonId") && Id(l, "unitId") == Id(source, "unitId") && Number(l, "number") == q.Lesson), "Question lesson mismatch.");
            Require(skills.Any(s => Id(s, "skillClusterId") == Id(source, "Skill_Cluster_ID") && Id(s, "lessonId") == Id(source, "lessonId")), "Question skill mismatch.");
            if (q.ImageId is Guid image) Require(Array(m, "assets").Any(a => Id(a, "imageId") == image), "Question image is absent from the manifest.");
        }
        return q;
    }
    internal static byte[] Png(string encoded, JsonElement asset)
    {
        byte[] bytes; try { Require(encoded.Length <= 7 * 1024 * 1024); bytes = Convert.FromBase64String(encoded); } catch (FormatException) { throw QuestionDataService.Error("Invalid PNG encoding."); }
        Require(bytes.Length == Number(asset, "length") && bytes.Length <= 5 * 1024 * 1024 && Hash(bytes) == Text(asset, "sha256"), "Image digest or length mismatch.");
        Require(bytes.Length >= 45 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }), "Invalid PNG signature.");
        var offset = 8; var first = true; var ended = false; var data = false;
        while (offset <= bytes.Length - 12)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset, 4)); Require(length <= bytes.Length - offset - 12, "Invalid PNG chunk length."); var n = (int)length; var type = Encoding.ASCII.GetString(bytes, offset + 4, 4);
            Require(Crc(bytes.AsSpan(offset + 4, n + 4)) == BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset + 8 + n, 4)), "Invalid PNG checksum.");
            if (first) { Require(type == "IHDR" && n == 13, "PNG header required."); var width = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset + 8, 4)); var height = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset + 12, 4)); Require(width is > 0 and <= 16384 && height is > 0 and <= 16384 && (long)width * height <= 40000000, "PNG dimensions exceed limits."); first = false; }
            if (type == "IDAT") data = true;
            offset += n + 12; if (type == "IEND") { Require(n == 0 && offset == bytes.Length && data); ended = true; break; }
        }
        Require(ended, "Incomplete PNG."); return bytes;
    }
    private static uint Crc(ReadOnlySpan<byte> bytes) { uint c = 0xffffffff; foreach (var v in bytes) { c ^= v; for (var i = 0; i < 8; i++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1; } return c ^ 0xffffffff; }
    internal static Uri Origin(string value)
    {
        Require(Uri.TryCreate(value, UriKind.Absolute, out var u) && string.IsNullOrEmpty(u!.UserInfo) && string.IsNullOrEmpty(u.Query) && string.IsNullOrEmpty(u.Fragment) && (u.Scheme == "https" || (u.Scheme == "http" && u.IsLoopback)), "A configured HTTPS catalog URL (or loopback HTTP) is required."); return u!;
    }
}
