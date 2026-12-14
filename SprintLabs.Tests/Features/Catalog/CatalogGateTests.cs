using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using Compass.Tests.Features.QuestionData;

using Infrastructure.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using Shared.Catalog;
using Shared.Exceptions;
using Shared.Requests.QuestionData;

using static Compass.Tests.Features.Catalog.CatalogPublicationTests;

namespace Compass.Tests.Features.Catalog;

public class CatalogGateTests
{
    private static CatalogPublicationService Service(QuestionDataServiceTests.Fixture f, DataHandler h) => new(f.Context, Microsoft.Extensions.Options.Options.Create(Options()), new HttpClient(h));
    private static async Task<CatalogReceipt> Stage(CatalogPublicationService s, JsonObject q, long generation = 0, Guid? old = null)
    { var r = await s.CreateAsync(Release(q, generation, old), default); await s.ChunkAsync(r.PublicationId, 0, Chunk(q), default); return await s.FinalizeAsync(r.PublicationId, default); }
    [Fact]
    public async Task Explicit_revision_retires_unmanaged_predecessor_without_losing_history()
    {
        await using var f=await QuestionDataServiceTests.Fixture.CreateAsync();var h=new DataHandler();var s=Service(f,h);
        var old=Source();var oldId=Guid.Parse(old["questionId"]!.ToString());
        await f.Service.PublishAsync(40,JsonSerializer.Deserialize<QuestionDataRequest>(old.ToJsonString(),Json)!,default);
        var next=Source();next["questionText"]="Replacement";
        var staged=await Stage(s,next,0,oldId);h.Receipt=staged with{Status="ready"};await s.ActivateAsync(staged.PublicationId,default);
        Assert.Equal(next["questionId"]!.ToString(),Assert.Single((await f.Service.GetBankAsync(new(){Grade=7},default)).Items).QuestionId.ToString());
        Assert.Single(await f.Service.GetQuestionsByIdAsync(new[]{oldId},default));
        await Assert.ThrowsAsync<GenericException>(()=>f.Service.EnsureLibraryQuestionsEligibleAsync(new[]{oldId},default));
    }
    [Theory]
    [InlineData("hash")]
    [InlineData("questionHash")]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("duplicate")]
    [InlineData("context")]
    [InlineData("publication")]
    [InlineData("status")]
    public async Task Any_inexact_data_receipt_leaves_bank_and_generation_unchanged(string mismatch)
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var h = new DataHandler(); var s = Service(f, h); var r = await Stage(s, Source());
        h.Receipt = mismatch switch { "hash" => r with { Status = "ready", ManifestSha256 = new string('a', 64) }, "context" => r with { Status = "ready", ContextId = Guid.NewGuid() }, "publication" => r with { Status = "ready", PublicationId = Guid.NewGuid() }, "status" => r with { Status = "staging" }, "missing" => r with { Status = "ready", Questions = new() }, "extra" => r with { Status = "ready", Questions = r.Questions.Append(new(Guid.NewGuid(), new string('a', 64))).ToList() }, "duplicate" => r with { Status = "ready", Questions = r.Questions.Concat(r.Questions).ToList() }, _ => r with { Status = "ready", Questions = new() { new(r.Questions[0].QuestionId, new string('a', 64)) } } };
        Assert.Equal(HttpStatusCode.Conflict, (await Assert.ThrowsAsync<GenericException>(() => s.ActivateAsync(r.PublicationId, default))).StatusCode);
        Assert.Empty((await f.Service.GetBankAsync(new() { Grade = 7 }, default)).Items); Assert.Equal(0, (await s.ContextAsync(ContextId, default)).Generation);
    }
    [Fact]
    public async Task Revision_retires_selection_preserves_history_and_stable_retry_never_reactivates_old()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var h = new DataHandler(); var s = Service(f, h); var old = Source(); var oldId = Guid.Parse(old["questionId"]!.ToString());
        var a = await Stage(s, old); h.Receipt = a with { Status = "ready" }; await s.ActivateAsync(a.PublicationId, default);
        var revised = Source(); revised["questionText"] = "Revised"; var b = await Stage(s, revised, 1, oldId); h.Receipt = b with { Status = "ready" }; await s.ActivateAsync(b.PublicationId, default);
        Assert.Equal(2, (await s.ContextAsync(ContextId, default)).Generation); Assert.Equal(revised["questionId"]!.ToString(), Assert.Single((await f.Service.GetBankAsync(new() { Grade = 7 }, default)).Items).QuestionId.ToString());
        await s.ActivateAsync(a.PublicationId, default); Assert.Equal(2, (await s.ContextAsync(ContextId, default)).Generation);
        Assert.Single(await f.Service.GetQuestionsByIdAsync(new[] { oldId }, default)); await f.Service.RecordAsync(new() { QuestionId = oldId, PlayerId = 101, MatchId = 10, TimeTakenSeconds = 1, SelectedAnswer = false }, default); Assert.True(Assert.Single((await f.Service.HistoryAsync(1, 101, 10, 1, 50, default)).Items).IsCorrect);
        await Assert.ThrowsAsync<GenericException>(() => f.Service.EnsureLibraryQuestionsEligibleAsync(new[] { oldId }, default));
        var stale = await Stage(s, Source()); h.Receipt = stale with { Status = "ready" }; Assert.Equal(HttpStatusCode.Conflict, (await Assert.ThrowsAsync<GenericException>(() => s.ActivateAsync(stale.PublicationId, default))).StatusCode);
    }
    [Fact]
    public async Task Pending_hidden_across_pool_lessons_and_ids_and_cutover_is_explicit()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var q = Source(); var h = new DataHandler(); var s = Service(f, h); await Stage(s, q); var id = Guid.Parse(q["questionId"]!.ToString());
        Assert.Empty(await f.Service.GetLiveGamePoolAsync("Egypt", 7, new(), 100, default)); Assert.Empty(await f.Service.GetLessonsAsync("Egypt", 7, new[] { "Science" }, new[] { 1 }, default)); await Assert.ThrowsAsync<GenericException>(() => f.Service.EnsureLibraryQuestionsEligibleAsync(new[] { id }, default));
        var unmanaged = QuestionDataTypesTests.Question("TrueOrFalse"); await f.Service.PublishAsync(40, unmanaged, default); Assert.Single((await f.Service.GetBankAsync(new() { Grade = 7 }, default)).Items);
        var strict = new QuestionDataService(f.Context, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["CatalogPublication:EnforcePublishedQuestions"] = "true" }).Build()); Assert.Empty((await strict.GetBankAsync(new() { Grade = 7 }, default)).Items);
    }
    [Fact]
    public async Task Inventory_does_not_write_and_adoption_requires_authoritative_native_equality()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var s = Service(f, new()); var q = Source(); var id = Guid.Parse(q["questionId"]!.ToString());
        CatalogInventoryRequest Request() => new() { Environment = "staging", Questions = new() { new(id, q.ToJsonString(), Hash(q.ToJsonString())) } };
        Assert.Equal("missing", Assert.Single((await s.InventoryAsync(Request(), default)).Items).Status); Assert.Empty(await f.Context.Set<Domain.Models.Catalog.CatalogRelease>().ToListAsync());
        await f.Service.PublishAsync(40, JsonSerializer.Deserialize<QuestionDataRequest>(q.ToJsonString(), Json)!, default); Assert.Equal("adoptable", Assert.Single((await s.InventoryAsync(Request(), default)).Items).Status);
        q["questionText"] = "Changed"; Assert.Equal("conflict", Assert.Single((await s.InventoryAsync(Request(), default)).Items).Status);
        var r = await s.CreateAsync(Release(q), default); await s.ChunkAsync(r.PublicationId, 0, Chunk(q), default); await Assert.ThrowsAsync<GenericException>(() => s.FinalizeAsync(r.PublicationId, default)); Assert.Empty(await f.Context.Set<Domain.Models.Catalog.CatalogQuestion>().ToListAsync());
    }
    [Fact]
    public async Task Chunk_digest_index_and_source_taxonomy_errors_are_atomic()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var s = Service(f, new()); var q = Source(); var r = await s.CreateAsync(Release(q), default); var c = Chunk(q);
        await Assert.ThrowsAsync<GenericException>(() => s.ChunkAsync(r.PublicationId, 0, c with { ChunkSha256 = new string('0', 64) }, default)); await s.ChunkAsync(r.PublicationId, 0, c, default);
        var padded = c.ChunkJson + " "; Assert.Equal(HttpStatusCode.Conflict, (await Assert.ThrowsAsync<GenericException>(() => s.ChunkAsync(r.PublicationId, 0, new() { ChunkJson = padded, ChunkSha256 = Hash(padded) }, default))).StatusCode);
        q["unitId"] = Guid.NewGuid().ToString(); var bad = await s.CreateAsync(Release(q), default); await Assert.ThrowsAsync<GenericException>(() => s.ChunkAsync(bad.PublicationId, 0, Chunk(q), default)); Assert.Equal(0, (await s.GetAsync(bad.PublicationId, default)).ReceivedQuestions);
    }
    [Fact]
    public async Task Shared_wire_fixture_round_trips_six_sources_and_immutable_png_to_game_url()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var path = Path.Combine(AppContext.BaseDirectory, "../../../Features/Catalog/catalog-contract-fixture.json"); using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(path)); var root = fixture.RootElement;
        var options = Options(); options.EnvironmentName = "local-catalog-test"; options.PublicAssetBaseUrl = "http://127.0.0.1:15153/media/catalog/questions/"; var h = new DataHandler(); var s = new CatalogPublicationService(f.Context, Microsoft.Extensions.Options.Options.Create(options), new HttpClient(h));
        var r = await s.CreateAsync(root.GetProperty("manifest").Deserialize<CatalogReleaseRequest>(Json)!, default); var i = 0; foreach (var c in root.GetProperty("chunks").EnumerateArray()) await s.ChunkAsync(r.PublicationId, i++, c.Deserialize<CatalogChunkRequest>(Json)!, default);
        r = await s.FinalizeAsync(r.PublicationId, default); Assert.Equal(6, r.ReceivedQuestions); Assert.Equal(1, r.ReceivedAssets); h.Receipt = r with { Status = "ready" }; await s.ActivateAsync(r.PublicationId, default);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["CatalogPublication:PublicAssetBaseUrl"] = options.PublicAssetBaseUrl }).Build(); var questions = new QuestionDataService(f.Context, configuration); var bank = await questions.GetBankAsync(new() { Grade = 7 }, default); Assert.Equal(6, bank.Total); Assert.All(bank.Items, q => Assert.Equal(8.125m, q.TimerSeconds));
        var game = (await questions.ProjectBankAsync(new() { Grade = 7 }, default))!.Value; var image = game.GetProperty("Questions").EnumerateArray().Single(q => q.TryGetProperty("ImageId", out _)); Assert.StartsWith(options.PublicAssetBaseUrl, image.GetProperty("ImageUrl").GetString()); var imageId = Guid.Parse(image.GetProperty("ImageId").GetString()!); Assert.Equal(70, (await s.AssetAsync(imageId, default))!.Length);
        foreach (var c in root.GetProperty("chunks").EnumerateArray()) { using var chunk = JsonDocument.Parse(c.GetProperty("chunkJson").GetString()!); foreach (var q in chunk.RootElement.GetProperty("questions").EnumerateArray()) { var id = q.GetProperty("questionId").GetGuid(); Assert.Equal(q.GetProperty("sourceJson").GetString(), (await f.Context.Set<Domain.Models.Catalog.CatalogQuestion>().SingleAsync(x => x.QuestionId == id)).SourceJson); } }
    }
    [Fact]
    public async Task Authentication_is_disabled_by_default_and_human_tokens_do_not_replace_key()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var o = Options(); var s = new CatalogPublicationService(f.Context, Microsoft.Extensions.Options.Options.Create(o), new HttpClient(new DataHandler()));
        Assert.Equal(HttpStatusCode.Unauthorized, Assert.Throws<GenericException>(() => s.Authenticate("Bearer human-jwt")).StatusCode); s.Authenticate(new string('k', 32)); o.Enabled = false; Assert.Equal(HttpStatusCode.ServiceUnavailable, Assert.Throws<GenericException>(() => s.Authenticate(new string('k', 32))).StatusCode);
    }
    [Fact]
    public async Task Taxonomy_identity_cannot_change_parent_context_or_number_across_releases()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var service = Service(f, new()); await Stage(service, Source());
        var q = Source(); q["unit"] = 2; var request = Release(q); var manifest = JsonNode.Parse(request.ManifestJson)!.AsObject(); manifest["taxonomy"]!["units"]![0]!["number"] = 2; var raw = manifest.ToJsonString(); var receipt = await service.CreateAsync(new() { ManifestJson = raw, ManifestSha256 = Hash(raw) }, default); await service.ChunkAsync(receipt.PublicationId, 0, Chunk(q), default);
        Assert.Equal(HttpStatusCode.Conflict, (await Assert.ThrowsAsync<GenericException>(() => service.FinalizeAsync(receipt.PublicationId, default))).StatusCode);
    }

    [Fact]
    public async Task Inventory_detects_child_id_owned_by_another_question_without_writing()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync(); var service = Service(f, new()); var first = Source("Ordering"); await Stage(service, first); var q = Source("Ordering"); var id = Guid.Parse(q["questionId"]!.ToString());
        var result = await service.InventoryAsync(new() { Environment = "staging", Questions = new() { new(id, q.ToJsonString(), Hash(q.ToJsonString())) } }, default);
        Assert.Equal("conflict", Assert.Single(result.Items).Status); Assert.Equal(1, await f.Context.Set<Domain.Models.QuestionData.Question>().CountAsync());
    }

}
