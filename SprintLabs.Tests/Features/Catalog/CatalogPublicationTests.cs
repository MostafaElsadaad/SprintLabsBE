using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;

using Compass.Tests.Features.QuestionData;

using Infrastructure.Services;

using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

using Shared.Options;
using Shared.Catalog;
using Shared.Exceptions;

namespace Compass.Tests.Features.Catalog;

public class CatalogPublicationTests
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    internal static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
    internal static readonly Guid ContextId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    internal static JsonObject Source(string type = "TrueOrFalse")
    {
        var q = JsonSerializer.SerializeToNode(QuestionDataTypesTests.Question(type), Json)!.AsObject();
        q["questionText"] = "???? ????";
        if (type == "MCQ") q["choices"] = new JsonArray(new JsonObject { ["choiceId"] = "c0", ["choiceText"] = "no", ["isCorrect"] = false }, new JsonObject { ["choiceId"] = "c1", ["choiceText"] = "yes", ["isCorrect"] = true });
        q["correctAnswer"] = type == "TrueOrFalse" ? false : null;
        foreach (var name in new[] { "curriculumId", "gradeId", "languageId", "subjectId", "termId", "unitId", "lessonId", "Skill_Cluster_ID" }) q[name] = Id(name);
        return q;
    }
    internal static string Id(string name) => name switch { "unitId" => "22222222-2222-4222-8222-222222222222", "lessonId" => "33333333-3333-4333-8333-333333333333", "Skill_Cluster_ID" => "44444444-4444-4444-8444-444444444444", _ => "55555555-5555-4555-8555-555555555555" };
    internal static CatalogReleaseRequest Release(JsonObject q, long generation = 0, Guid? replaces = null)
    {
        var c = new JsonObject { ["contextId"] = ContextId.ToString() };
        foreach (var name in new[] { "curriculumId", "gradeId", "languageId", "subjectId", "termId", "curriculum", "grade", "language", "subject", "term" }) c[name] = q[name]!.DeepClone();
        var m = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["publicationId"] = Guid.NewGuid().ToString(),
            ["environment"] = "staging",
            ["contextId"] = ContextId.ToString(),
            ["expectedGeneration"] = generation,
            ["questions"] = new JsonArray(new JsonObject { ["questionId"] = q["questionId"]!.DeepClone(), ["sourceSha256"] = Hash(q.ToJsonString()), ["replacesQuestionId"] = replaces?.ToString() }),
            ["taxonomy"] = new JsonObject { ["context"] = c, ["units"] = new JsonArray(new JsonObject { ["unitId"] = Id("unitId"), ["number"] = 1, ["title"] = "Unit" }), ["lessons"] = new JsonArray(new JsonObject { ["lessonId"] = Id("lessonId"), ["unitId"] = Id("unitId"), ["number"] = 1, ["title"] = "Lesson" }), ["skills"] = new JsonArray(new JsonObject { ["skillClusterId"] = Id("Skill_Cluster_ID"), ["lessonId"] = Id("lessonId"), ["name"] = "Skill", ["position"] = 0 }) },
            ["assets"] = new JsonArray()
        };
        return new() { ManifestJson = m.ToJsonString(), ManifestSha256 = Hash(m.ToJsonString()) };
    }
    internal static CatalogChunkRequest Chunk(JsonObject q) { var s = new JsonObject { ["questions"] = new JsonArray(new JsonObject { ["questionId"] = q["questionId"]!.DeepClone(), ["sourceJson"] = q.ToJsonString() }), ["assets"] = new JsonArray() }.ToJsonString(); return new() { ChunkJson = s, ChunkSha256 = Hash(s) }; }
    internal sealed class DataHandler : HttpMessageHandler
    {
        public CatalogReceipt? Receipt;
        public HttpStatusCode Status = HttpStatusCode.OK;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Assert.Equal(new string('d', 32), request.Headers.GetValues("X-Catalog-Key").Single()); return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(JsonSerializer.Serialize(Receipt, Json), Encoding.UTF8, "application/json") }); }
    }
    internal static CatalogPublicationOptions Options() => new() { Enabled = true, EnvironmentName = "staging", ApiKey = new string('k', 32), DataApiKey = new string('d', 32), DataBaseUrl = "http://127.0.0.1:9999" };
    [Fact]
    public async Task Staged_questions_hidden_until_exact_data_receipt_then_retry_stable()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var h = new DataHandler(); var s = new CatalogPublicationService(f.Context, Microsoft.Extensions.Options.Options.Create(Options()), new HttpClient(h));
        var q = Source(); var r = await s.CreateAsync(Release(q), default); await s.ChunkAsync(r.PublicationId, 0, Chunk(q), default); r = await s.FinalizeAsync(r.PublicationId, default);
        Assert.Equal("staged", r.Status); Assert.Empty((await f.Service.GetBankAsync(new() { Grade = 7 }, default)).Items); Assert.Empty(await f.Service.GetJourneyCatalogueAsync(default));
        h.Status = HttpStatusCode.NotFound; Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Assert.ThrowsAsync<GenericException>(() => s.ActivateAsync(r.PublicationId, default))).StatusCode);
        h.Status = HttpStatusCode.OK; h.Receipt = r with { Status = "ready", Environment = "production" }; Assert.Equal(HttpStatusCode.Conflict, (await Assert.ThrowsAsync<GenericException>(() => s.ActivateAsync(r.PublicationId, default))).StatusCode);
        h.Receipt = r with { Status = "ready" }; var active = await s.ActivateAsync(r.PublicationId, default); Assert.Equal(1, active.Generation); Assert.Equal(JsonSerializer.Serialize(active, Json), JsonSerializer.Serialize(await s.ActivateAsync(r.PublicationId, default), Json));
        Assert.False(Assert.Single((await f.Service.GetBankAsync(new() { Grade = 7 }, default)).Items).CorrectAnswer);
    }
    [Theory]
    [InlineData("MCQ")]
    [InlineData("TrueOrFalse")]
    [InlineData("FillBlank")]
    [InlineData("Ordering")]
    [InlineData("MatchingPairs")]
    [InlineData("DragAndDrop")]
    public async Task All_native_types_stage_and_preserve_exact_source(string type)
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var h = new DataHandler(); var s = new CatalogPublicationService(f.Context, Microsoft.Extensions.Options.Options.Create(Options()), new HttpClient(h)); var q = Source(type); var req = Release(q); var r = await s.CreateAsync(req, default);
        Assert.Equal(JsonSerializer.Serialize(r, Json), JsonSerializer.Serialize(await s.CreateAsync(req, default), Json)); await s.ChunkAsync(r.PublicationId, 0, Chunk(q), default); await s.ChunkAsync(r.PublicationId, 0, Chunk(q), default);
        r = await s.FinalizeAsync(r.PublicationId, default); h.Receipt = r with { Status = "ready" }; await s.ActivateAsync(r.PublicationId, default);
        var served = Assert.Single((await f.Service.GetBankAsync(new() { Grade = 7 }, default)).Items); Assert.Equal(q["questionId"]!.ToString(), served.QuestionId.ToString()); Assert.Equal("???? ????", served.QuestionText);
        Assert.Equal(q.ToJsonString(), (await f.Context.Set<Domain.Models.Catalog.CatalogQuestion>().SingleAsync()).SourceJson);
    }
    [Fact]
    public async Task Partial_chunks_never_stage_and_changed_source_cannot_overwrite()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var s = new CatalogPublicationService(f.Context, Microsoft.Extensions.Options.Options.Create(Options()), new HttpClient(new DataHandler())); var q = Source(); var r = await s.CreateAsync(Release(q), default);
        await Assert.ThrowsAsync<GenericException>(() => s.FinalizeAsync(r.PublicationId, default)); Assert.Equal(0, await f.Context.Set<Domain.Models.QuestionData.Question>().CountAsync());
        await s.ChunkAsync(r.PublicationId, 0, Chunk(q), default); await s.FinalizeAsync(r.PublicationId, default); q["questionText"] = "changed"; var other = await s.CreateAsync(Release(q), default); await s.ChunkAsync(other.PublicationId, 0, Chunk(q), default); Assert.Equal(HttpStatusCode.Conflict, (await Assert.ThrowsAsync<GenericException>(() => s.FinalizeAsync(other.PublicationId, default))).StatusCode);
    }
}
