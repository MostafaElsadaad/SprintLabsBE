using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Domain.Models.Catalog;
using Shared.Responses;
using API.Authentication;
using API.Controllers;
using API.Exceptions;
using Application;
using Asp.Versioning;
using Domain.Services;
using Infrastructure.DataAccess;
using Infrastructure.Services;
using Infrastructure.Repositories;
using Domain.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace Compass.Tests.Features.QuestionData;

public class QuestionDataApiTests
{
    [Theory]
    [InlineData(7, PlayerJourney.National, PlayerJourney.Baccalaureate)]
    [InlineData(11, PlayerJourney.Baccalaureate, PlayerJourney.National)]
    public async Task Game_labels_resolve_to_published_questions_and_dashboard_keeps_original_keys(
        int grade, string label, string wrongLabel)
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var q = QuestionDataTypesTests.Question("TrueOrFalse");
        q.Grade = grade;
        q.Curriculum = PlayerJourney.NationalKey;
        await f.Service.PublishAsync(40, q, default);
        var legacy = QuestionDataTypesTests.Question("TrueOrFalse");
        legacy.Curriculum = "Event"; legacy.Grade = grade;
        await f.Service.PublishAsync(40, legacy, default);
        var managed = new CatalogQuestion { QuestionId = q.QuestionId, ContextId = Guid.NewGuid(),
            SourceJson = JsonSerializer.Serialize(q, new JsonSerializerOptions(JsonSerializerDefaults.Web)) };
        f.Context.Set<CatalogQuestion>().Add(managed);
        await f.Context.SaveChangesAsync();
        using var server = Server(f, null); using var client = server.CreateClient();
        var route = $"/api/v1/Question?grade={grade}&unit=1&subject=Science&curriculum=";
        async Task<string?[]> Names() => (await client.GetFromJsonAsync<JsonElement>("/api/v1/Question/journeys"))
            .GetProperty("data").EnumerateArray().Select(x => x.GetProperty("curriculum").GetString()).ToArray();
        Assert.DoesNotContain(label, await Names());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route + label)).StatusCode);
        managed.Active = true;
        await f.Context.SaveChangesAsync();
        var names = await Names();
        Assert.Contains(label, names);
        Assert.DoesNotContain(PlayerJourney.PreviousNational, names);
        Assert.Equal(grade == 11 ? HttpStatusCode.NotFound : HttpStatusCode.OK,
            (await client.GetAsync(route + PlayerJourney.PreviousNational)).StatusCode);
        Assert.Contains("Event", names);
        Assert.DoesNotContain(wrongLabel, names);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route + wrongLabel)).StatusCode);
        var data = await client.GetFromJsonAsync<JsonElement>(route + label);
        var question = Assert.Single(data.GetProperty("data").GetProperty("payloadJson").GetProperty("Questions").EnumerateArray());
        Assert.Equal(q.QuestionId.ToString(), question.GetProperty("QuestionId").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(route + "Event")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-User", "40");
        var admin = await Names();
        Assert.Contains(PlayerJourney.NationalKey, admin);
        Assert.Contains("Event", admin);
        Assert.DoesNotContain(label, admin);
    }

    [Fact]
    public async Task British_Journeys_accept_either_name_and_admin_retains_the_storage_key()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var q = QuestionDataTypesTests.Question("TrueOrFalse");
        q.Curriculum = "IG";
        await f.Service.PublishAsync(40, q, default);
        using var server = Server(f, null); using var client = server.CreateClient();
        async Task<string?[]> Names() => (await client.GetFromJsonAsync<JsonElement>("/api/v1/Question/journeys"))
            .GetProperty("data").EnumerateArray().Select(x => x.GetProperty("curriculum").GetString()).ToArray();
        Assert.Single(await Names(), name => name == "British (IGCSE)");
        Assert.DoesNotContain("IG", await Names());
        foreach (var label in new[] { "IG", "British (IGCSE)" })
        {
            var data = await client.GetFromJsonAsync<JsonElement>("/api/v1/Question?grade=7&curriculum=" + Uri.EscapeDataString(label));
            var item = Assert.Single(data.GetProperty("data").GetProperty("payloadJson").GetProperty("Questions").EnumerateArray());
            Assert.Equal(q.QuestionId.ToString(), item.GetProperty("QuestionId").GetString());
        }
        client.DefaultRequestHeaders.Add("X-Test-User", "40");
        Assert.Contains("IG", await Names());
        Assert.DoesNotContain("British (IGCSE)", await Names());
    }

    [Fact]
    public async Task Game_get_reads_all_six_types_even_when_the_legacy_table_is_absent()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var ids = new List<Guid>();
        foreach (var type in new[] { "MCQ", "TrueOrFalse", "FillBlank", "Ordering", "MatchingPairs", "DragAndDrop" })
        {
            var q = QuestionDataTypesTests.Question(type);
            if (type == "MCQ") q.Choices = new()
            {
                new() { ChoiceId = "atom-c1", ChoiceText = "Atom", IsCorrect = true },
                new() { ChoiceId = "atom-c2", ChoiceText = "Cell", IsCorrect = false }
            };
            await f.Service.PublishAsync(40, q, default);
            ids.Add(q.QuestionId);
        }
        await f.Context.Database.ExecuteSqlRawAsync("DROP TABLE LegacyQuestionPacks");
        using var server = Server(f, null); using var client = server.CreateClient();
        var result = await client.GetFromJsonAsync<JsonElement>("/api/v1/Question?grade=7");
        var data = result.GetProperty("data");
        var questions = data.GetProperty("payloadJson").GetProperty("Questions");
        Assert.Equal(6, questions.GetArrayLength());
        Assert.Equal(ids.Order(), questions.EnumerateArray().Select(x => Guid.Parse(x.GetProperty("QuestionId").GetString()!)).Order());
        Assert.Equal(new[] { 0, 1, 2, 3, 5, 6 }, questions.EnumerateArray().Select(x => x.GetProperty("Type").GetInt32()).Order());
        Assert.Equal(0, data.GetProperty("id").GetInt64());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("assignment").ValueKind);
        Assert.Equal(DateTime.UnixEpoch, data.GetProperty("createdAt").GetDateTime());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/Question?grade=5")).StatusCode);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("")]
    public async Task Assignment_selection_is_rejected_without_legacy_access(string assignment)
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        await f.Context.Database.ExecuteSqlRawAsync("DROP TABLE LegacyQuestionPacks");
        using var server = Server(f, null); using var client = server.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/v1/Question?grade=5&assignment={assignment}")).StatusCode);
    }

    [Fact]
    public async Task Match_packs_shuffle_without_replacement_and_only_supplement_a_short_unit_in_scope()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        async Task<Guid> Add(int unit, int grade = 7, string subject = "Science", string language = "en",
            int term = 1, string curriculum = "IG")
        {
            var q = QuestionDataTypesTests.Question("TrueOrFalse");
            q.Curriculum = curriculum; q.Unit = unit; q.Grade = grade; q.Subject = subject;
            q.Language = language; q.Term = term; q.QuestionText = q.QuestionId.ToString();
            await f.Service.PublishAsync(40, q, default);
            return q.QuestionId;
        }
        var one = await Add(2);
        var others = new HashSet<Guid>();
        for (var i = 0; i < 20; i++) others.Add(await Add(5));
        await Add(5, grade: 8);
        await Add(5, subject: "Math");
        await Add(8, language: "ar");
        await Add(8, term: 2);
        await Add(5, curriculum: "DUMMY");
        var inactive = await Add(5);
        f.Context.Set<CatalogQuestion>().Add(new CatalogQuestion { QuestionId = inactive, ContextId = Guid.NewGuid(), Active = false });
        await f.Context.SaveChangesAsync();
        using var server = Server(f, null); using var client = server.CreateClient();
        const string route = "/api/v1/Question?grade=7&curriculum=British%20%28IGCSE%29&subject=Science&unit=";
        async Task<Guid[]> Read(string suffix)
        {
            var response = await client.GetAsync(route + suffix);
            response.EnsureSuccessStatusCode();
            Assert.True(response.Headers.CacheControl?.NoStore);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            return json.GetProperty("data").GetProperty("payloadJson").GetProperty("Questions")
                .EnumerateArray().Select(x => x.GetProperty("QuestionId").GetGuid()).ToArray();
        }
        Assert.Equal(one, Assert.Single(await Read("2")));
        Assert.True(others.SetEquals(await Read("5")));
        client.DefaultRequestHeaders.Add("X-Real-IP", "192.0.2.7");
        Assert.Equal(one, Assert.Single(await Read("2&count=10")));
        Assert.Equal(one, Assert.Single(await Read("2&lesson=1")));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route + "99")).StatusCode);
        var sparse = await Read("2");
        Assert.Equal(11, sparse.Distinct().Count());
        Assert.Equal(one, sparse[0]);
        Assert.All(sparse.Skip(1), id => Assert.Contains(id, others));
        var seen = new HashSet<Guid>();
        for (var i = 0; i < 5; i++)
        {
            var pack = await Read("5");
            Assert.Equal(11, pack.Length);
            Assert.Equal(11, pack.Distinct().Count());
            Assert.All(pack, id => Assert.Contains(id, others));
            seen.UnionWith(pack.Take(10));
        }
        Assert.True(seen.Count > 10);
    }

    [Fact]
    public async Task Compatible_get_filters_new_rows_and_limits_count_without_authentication()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        for (var i = 0; i < 12; i++)
        {
            var q = QuestionDataTypesTests.Question("TrueOrFalse");
            q.QuestionText = $"Question {i}";
            await f.Service.PublishAsync(40, q, default);
        }
        var excluded = QuestionDataTypesTests.Question("TrueOrFalse");
        excluded.Unit = 2;
        await f.Service.PublishAsync(40, excluded, default);
        using var server = Server(f, null); using var client = server.CreateClient();
        var result = await client.GetFromJsonAsync<JsonElement>("/api/v1/Question?curriculum=Egypt&grade=7&unit=1&count=10");
        var questions = result.GetProperty("data").GetProperty("payloadJson").GetProperty("Questions");
        Assert.Equal(10, questions.GetArrayLength());
        Assert.DoesNotContain(questions.EnumerateArray(), x => x.GetProperty("QuestionId").GetString() == excluded.QuestionId.ToString());
        var fewer = await client.GetFromJsonAsync<JsonElement>("/api/v1/Question?grade=7&unit=2&count=10");
        Assert.Single(fewer.GetProperty("data").GetProperty("payloadJson").GetProperty("Questions").EnumerateArray());
        foreach (var count in new[] { 0, -1, 2001 })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/v1/Question?grade=7&count={count}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/Question?grade=7&unit=3&count=10")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/Question?grade=7&assignment=1&count=10")).StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Admin_publishes_nonnegative_term_and_all_bank_routes_filter_it(int term)
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var q = QuestionDataTypesTests.Question("TrueOrFalse"); q.Term = term;
        var credential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        using var server = Server(f, credential); using var client = server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "40");
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/Question/bank", q)).StatusCode);
        foreach (var route in new[] { "/api/v1/Question", "/api/v1/Question/bank", "/api/v1/Question/bank/admin", "/api/v1/Question/bank/server" })
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("GameServer", credential);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{route}?grade=7&term={term}")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{route}?grade=7&term=-1")).StatusCode);
        }
        q.QuestionId = Guid.NewGuid(); q.Term = -1;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/Question/bank", q)).StatusCode);
    }

    [Fact]
    public async Task Existing_get_returns_new_bank_in_unity_format_without_authentication()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var q = QuestionDataTypesTests.Question("TrueOrFalse"); q.TimerSeconds = 7.25m;
        await f.Service.PublishAsync(40, q, default);
        var credential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        using var server = Server(f, credential); using var client = server.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/Question?grade=7")).StatusCode);
        var result = await client.GetFromJsonAsync<JsonElement>("/api/v1/Question?grade=7&unit=1");
        var first = result.GetProperty("data").GetProperty("payloadJson").GetProperty("Questions")[0];
        Assert.Equal(q.QuestionId.ToString(), first.GetProperty("QuestionId").GetString());
        Assert.Equal(7.25m, first.GetProperty("TrueOrFalse").GetProperty("Timer").GetDecimal());
        Assert.False(first.GetProperty("TrueOrFalse").GetProperty("CorrectAnswer").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/Question?grade=7&unit=2")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("GameServer", "invalid-credential");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/Question?grade=7&unit=1")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("GameServer", credential);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/Question/history", new
            { playerId = 101, questionId = q.QuestionId, matchId = 10, selectedAnswer = false, timeTakenMs = 4200 })).StatusCode);
    }

    [Fact]
    public async Task Admin_can_convert_legacy_pack_and_existing_get_keeps_unity_payload_shape()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        using var server = Server(f, null); using var client = server.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/Question?grade=5")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-User", "1");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/v1/Question/bank/import-legacy/1", null)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-User"); client.DefaultRequestHeaders.Add("X-Test-User", "40");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/v1/Question/bank/import-legacy/1", null)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-User");
        var converted = await client.GetFromJsonAsync<JsonElement>("/api/v1/Question?grade=5");
        var data = converted.GetProperty("data");
        Assert.Equal(0, data.GetProperty("id").GetInt64());
        Assert.Equal(1, data.GetProperty("version").GetInt32());
        Assert.Equal(5, data.GetProperty("payloadJson").GetProperty("Questions").GetArrayLength());
        var first = data.GetProperty("payloadJson").GetProperty("Questions").EnumerateArray().Single(x => x.GetProperty("Type").GetInt32() == 0);
        Assert.True(Guid.TryParse(first.GetProperty("QuestionId").GetString(), out _));
        Assert.Equal(8m, first.GetProperty("MCQ").GetProperty("Timer").GetDecimal());
        var limited = await client.GetFromJsonAsync<JsonElement>("/api/v1/Question?curriculum=DUMMY&grade=5&unit=1&count=2");
        var imported = limited.GetProperty("data").GetProperty("payloadJson").GetProperty("Questions");
        Assert.Equal(2, imported.GetArrayLength());
        Assert.All(imported.EnumerateArray(), x => Assert.True(Guid.TryParse(x.GetProperty("QuestionId").GetString(), out _)));
    }

    [Fact]
    public async Task Server_reads_and_history_writes_reject_player_credentials_and_accept_configured_server()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var q = QuestionDataTypesTests.Question("TrueOrFalse"); await f.Service.PublishAsync(40, q, default);
        var credential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        using var server = Server(f, credential); using var client = server.CreateClient();
        var body = QuestionDataTypesTests.Response(q);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/Question/history", body)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-User", "1");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/Question/bank/server?grade=7")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/Question/history", body)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("GameServer", credential);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/Question/bank/server?grade=7")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/Question/history", body)).StatusCode);
        var export = await client.GetFromJsonAsync<JsonElement>("/api/v1/Question/history/server/players/101");
        Assert.False(export.GetProperty("data").GetProperty("items")[0].GetProperty("selectedAnswer").GetBoolean());
        var historyId = export.GetProperty("data").GetProperty("items")[0].GetProperty("historyId").GetInt64();
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/v1/Question/history/{historyId}", body)).StatusCode);
        Assert.Single((await f.Service.HistoryAsync(null, 101, null, 1, 50, default)).Items);
        body.SelectedAnswer = true;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/v1/Question/history/{historyId}", body)).StatusCode);
    }

    [Fact]
    public async Task Display_omits_answer_keys_and_correct_matching_associations()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        foreach (var type in new[] { "TrueOrFalse", "FillBlank", "Ordering", "MatchingPairs", "DragAndDrop" })
            await f.Service.PublishAsync(40, QuestionDataTypesTests.Question(type), default);
        using var server = Server(f, null); using var client = server.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/Question/bank?grade=7")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-User", "1");
        var response = await client.GetAsync("/api/v1/Question/bank?grade=7");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        foreach (var hidden in new[] { "correctAnswer", "acceptedAnswers", "correctPosition", "isCorrect", "pairId", "blankAnswers" })
            Assert.DoesNotContain(hidden, text);
        using var parsed = JsonDocument.Parse(text);
        var matching = parsed.RootElement.GetProperty("data").GetProperty("items").EnumerateArray().Single(x => x.GetProperty("questionType").GetString() == "MatchingPairs");
        Assert.Equal("left-0", matching.GetProperty("matchingLeft")[0].GetProperty("id").GetString());
        Assert.Equal("right-0", matching.GetProperty("matchingRight")[0].GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/Question/bank/admin?grade=7")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/Question/bank?grade=7&pageSize=201")).StatusCode);
    }

    [Fact]
    public async Task Publishing_requires_admin_and_player_history_cannot_be_spoofed()
    {
        await using var f = await QuestionDataServiceTests.Fixture.CreateAsync();
        var q = QuestionDataTypesTests.Question("TrueOrFalse");
        using var server = Server(f, null); using var client = server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "1");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/v1/Question/bank", q)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-User"); client.DefaultRequestHeaders.Add("X-Test-User", "40");
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/Question/bank", q)).StatusCode);
        await f.Service.RecordAsync(QuestionDataTypesTests.Response(q), default);
        client.DefaultRequestHeaders.Remove("X-Test-User"); client.DefaultRequestHeaders.Add("X-Test-User", "2");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/Question/history/players/101?userId=1")).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-User"); client.DefaultRequestHeaders.Add("X-Test-User", "1");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/Question/history/players/101")).StatusCode);
    }

    private static TestServer Server(QuestionDataServiceTests.Fixture f, string? credential) => new(new WebHostBuilder()
        .ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        { ["GameServer:ApiKey"] = credential, ["Questions:MatchServerAddress"] = "192.0.2.7",
            ["JWTOptions:Secret"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)) }))
        .ConfigureServices(services =>
        {
            services.AddLogging(x => x.ClearProviders());
            services.AddControllers().AddApplicationPart(typeof(QuestionDataController).Assembly);
            services.AddApiVersioning(x => { x.DefaultApiVersion = new ApiVersion(1, 0); x.ApiVersionReader = new UrlSegmentApiVersionReader(); });
            services.AddApplicationServices(new ConfigurationBuilder().Build());
            services.AddSingleton<ApplicationDbContext>(f.Context);
            services.AddIdentityCore<User>().AddEntityFrameworkStores<ApplicationDbContext>();
            services.AddScoped<IUserService, UserService>();
            services.AddSingleton<IQuestionDataService>(f.Service);
            services.AddScoped(typeof(IBaseRepository<>), typeof(BaseRepository<>));
            services.AddAuthentication("TestPlayer").AddScheme<AuthenticationSchemeOptions, TestPlayerHandler>("TestPlayer", _ => { })
                .AddScheme<AuthenticationSchemeOptions, GameServerAuthenticationHandler>(GameServerAuthenticationHandler.SchemeName, _ => { });
            services.AddAuthorization();
        }).Configure(app =>
        {
            app.UseMiddleware<GlobalExceptionHandler>(); app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
            app.UseEndpoints(x => x.MapControllers());
        }));

    private sealed class TestPlayerHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!long.TryParse(Request.Headers["X-Test-User"], out var id)) return Task.FromResult(AuthenticateResult.NoResult());
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(
                new ClaimsIdentity(new[] { new Claim("userId", id.ToString()) }, Scheme.Name)), Scheme.Name)));
        }
    }
}
