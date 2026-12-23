using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using API.Controllers;
using API.Exceptions;
using Application;
using Asp.Versioning;
using Domain.Models;
using Domain.Models.Catalog;
using Domain.Models.QuestionData;
using Infrastructure.Services;
using Domain.Repositories;
using Domain.Services;
using FluentAssertions;
using Infrastructure.DataAccess;
using Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Responses;

namespace Compass.Tests.Features.B2CPlayerProfileSupport;

public class PlayerSetupTests
{
    private const string Route = "/api/v1/PlayerProfiles/me/setup";
    private static object Valid(string nickname = "Space Explorer", int grade = 7, string? gender = null) => new
        { nickname, grade, curriculum = "Egyptian National", language = "en", gender };

    [Fact]
    public async Task First_login_requires_setup_then_save_roundtrips_without_changing_account_or_wallet()
    {
        using var f = new Fixture(); await f.SeedAsync(); using var c = f.Server.CreateClient();
        c.DefaultRequestHeaders.Add("X-Test-User", "10");
        var initial = (await c.GetFromJsonAsync<JsonElement>(Route)).GetProperty("data");
        initial.GetProperty("requiresSetup").GetBoolean().Should().BeTrue();
        (await c.PostAsJsonAsync(Route, Valid(gender: " female "))).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync(Route, Valid())).EnsureSuccessStatusCode();
        var saved = (await c.GetFromJsonAsync<JsonElement>(Route)).GetProperty("data");
        saved.GetProperty("requiresSetup").GetBoolean().Should().BeFalse();
        saved.GetProperty("nickname").GetString().Should().Be("Space Explorer");
        saved.GetProperty("grade").GetInt32().Should().Be(7);
        saved.GetProperty("curriculum").GetString().Should().Be("Egyptian National");
        saved.GetProperty("language").GetString().Should().Be("en");
        saved.GetProperty("gender").GetString().Should().Be("female");
        var profile = (await c.GetFromJsonAsync<JsonElement>("/api/v1/Users/me/player-profile")).GetProperty("data");
        profile.GetProperty("name").GetString().Should().Be("Space Explorer");
        profile.GetProperty("curriculum").GetString().Should().Be("Egyptian National");
        using var db = f.Context();
        (await db.Players.SingleAsync(x => x.Id == 100)).Gold.Should().Be(5);
        (await db.Players.SingleAsync(x => x.Id == 100)).Experience.Should().Be(50);
        (await db.Players.SingleAsync(x => x.Id == 100)).Gender.Should().Be("female");
        (await db.Users.SingleAsync(x => x.Id == 10)).Name.Should().Be("Current");
        (await db.Players.SingleAsync(x => x.Id == 200)).Name.Should().Be("Other");
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    public async Task Unsupported_gender_is_rejected_without_partial_write(string gender)
    {
        using var f = new Fixture(); await f.SeedAsync(); using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        (await c.PostAsJsonAsync(Route, Valid(gender: gender))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var db = f.Context();
        var player = await db.Players.SingleAsync(x => x.Id == 100);
        player.Name.Should().Be("Current");
        player.Gender.Should().BeNull();
    }

    [Theory]
    [InlineData(6)] [InlineData(13)] [InlineData(0)]
    public async Task Unsupported_grade_is_rejected_without_partial_write(int grade)
    {
        using var f = new Fixture(); await f.SeedAsync(); using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        (await c.PostAsJsonAsync(Route, Valid(grade: grade))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var db = f.Context(); (await db.Players.SingleAsync(x => x.Id == 100)).Name.Should().Be("Current");
    }

    [Theory]
    [InlineData("", "Egyptian National", "en")]
    [InlineData("Test", "Unknown", "en")]
    [InlineData("Test", "IG", "Arabic")]
    [InlineData("Test", "Egyptian National", "Unknown")]
    public async Task Invalid_or_unlisted_values_are_rejected(string nickname, string curriculum, string language)
    {
        using var f = new Fixture(); await f.SeedAsync(); using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        (await c.PostAsJsonAsync(Route, new { nickname, grade = 7, curriculum, language })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static Guid AddQuestion(ApplicationDbContext db, string curriculum, int grade, bool active = true, string language = "en")
    {
        var id = Guid.NewGuid();
        db.Set<Question>().Add(new Question { QuestionId = id, Curriculum = curriculum, Language = language,
            Grade = grade, Subject = "Science", Unit = 1, Lesson = 1, Term = 1, QuestionText = "Test", QuestionType = Domain.Enums.QuestionType.MCQ });
        db.Set<CatalogQuestion>().Add(new CatalogQuestion { QuestionId = id, ContextId = Guid.NewGuid(), Active = active });
        return id;
    }

    [Fact]
    public async Task Setup_requires_live_grades_and_separates_grade_11_even_with_the_same_Atlas_key()
    {
        using var f = new Fixture(); await f.SeedAsync();
        using var db = f.Context();
        foreach (var other in new[] { "DUMMY", "Event", "ArabicLaTeXTest", "SprintLab Test High School", "Unknown" })
            AddQuestion(db, other, 7);
        AddQuestion(db, "IG", 7, active: false);
        AddQuestion(db, "Eg National", 7, language: "ar");
        AddQuestion(db, "Eg National", 9);
        AddQuestion(db, "Eg National", 10);
        AddQuestion(db, "Eg National", 12);
        var eight = AddQuestion(db, "Eg National", 8, active: false);
        var eleven = AddQuestion(db, "Eg National", 11, active: false);
        await db.SaveChangesAsync();
        using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        async Task<JsonElement> Options() => (await c.GetFromJsonAsync<JsonElement>("/api/v1/PlayerProfiles/setup-options")).GetProperty("data");
        var data = await Options();
        data.GetProperty("grades").EnumerateArray().Select(x => x.GetInt32()).Should().Equal(7, 9, 10);
        data.GetProperty("genders").EnumerateArray().Select(x => x.GetString()).Should().Equal("male", "female");
        var pairs = data.GetProperty("educationOptions").EnumerateArray().ToArray();
        pairs.Select(x => x.GetProperty("language").GetString()).Should().Equal("ar", "en");
        pairs.Should().OnlyContain(x => x.GetProperty("curriculum").GetString() == PlayerJourney.National);
        (await c.PostAsJsonAsync(Route, Valid(grade: 8))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        foreach (var name in new[] { "DUMMY", "Event", "IG", "British (IGCSE)", "Eg National", PlayerJourney.Baccalaureate })
            (await c.PostAsJsonAsync(Route, new { nickname = "Player", grade = 7, curriculum = name, language = "en" }))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        foreach (var id in new[] { eight, eleven }) (await db.Set<CatalogQuestion>().FindAsync(id))!.Active = true;
        await db.SaveChangesAsync();
        data = await Options();
        data.GetProperty("grades").EnumerateArray().Select(x => x.GetInt32()).Should().Equal(7, 8, 9, 10, 11);
        (await c.PostAsJsonAsync(Route, Valid(grade: 11))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.PostAsJsonAsync(Route, Valid(grade: 8))).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync(Route, new { nickname = "Player", grade = 11, curriculum = PlayerJourney.Baccalaureate, language = "en" }))
            .EnsureSuccessStatusCode();
        var settings = (await c.GetFromJsonAsync<JsonElement>(Route)).GetProperty("data");
        settings.GetProperty("curriculum").GetString().Should().Be(PlayerJourney.Baccalaureate);
        (await c.PatchAsJsonAsync("/api/v1/PlayerProfiles/me", new { grade = 7 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Previous_national_label_still_loads_and_saves_with_the_current_Journey_name()
    {
        using var f = new Fixture(); await f.SeedAsync();
        using var db = f.Context();
        var player = await db.Players.SingleAsync(x => x.Id == 100);
        player.Curriculum = "Egyptian National Curriculum";
        player.Language = "en";
        player.Grade = 7;
        await db.SaveChangesAsync();
        using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        foreach (var path in new[] { Route, "/api/v1/Users/me/player-profile" })
        {
            var profile = (await c.GetFromJsonAsync<JsonElement>(path)).GetProperty("data");
            profile.GetProperty("curriculum").GetString().Should().Be("Egyptian National");
            if (path == Route) profile.GetProperty("requiresSetup").GetBoolean().Should().BeFalse();
        }
        var options = (await c.GetFromJsonAsync<JsonElement>("/api/v1/PlayerProfiles/setup-options")).GetProperty("data");
        options.GetProperty("educationOptions")[0].GetProperty("curriculum").GetString().Should().Be("Egyptian National");
        (await c.PatchAsJsonAsync("/api/v1/PlayerProfiles/me", new { grade = 11 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var result = await c.PostAsJsonAsync(Route, new { nickname = "Explorer", grade = 7,
            curriculum = "Egyptian National Curriculum", language = "en" });
        result.EnsureSuccessStatusCode();
        await db.Entry(player).ReloadAsync();
        player.Curriculum.Should().Be("Egyptian National");
    }

    [Fact]
    public async Task Fresh_signup_can_choose_British_only_for_playable_grades_and_languages()
    {
        using var f = new Fixture(); await f.SeedAsync();
        using var db = f.Context();
        var legacy = AddQuestion(db, "IG", 7);
        db.Remove((await db.Set<CatalogQuestion>().FindAsync(legacy))!);
        AddQuestion(db, "IG", 8, active: false);
        AddQuestion(db, "Eg National", 8);
        await db.SaveChangesAsync();
        using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        var data = (await c.GetFromJsonAsync<JsonElement>("/api/v1/PlayerProfiles/setup-options")).GetProperty("data");
        var option = data.GetProperty("educationOptions").EnumerateArray()
            .Single(x => x.GetProperty("curriculum").GetString() == PlayerJourney.British);
        option.GetProperty("language").GetString().Should().Be("en");
        Task<HttpResponseMessage> Save(int grade, string language) => c.PostAsJsonAsync(Route,
            new { nickname = "Player", grade, curriculum = PlayerJourney.British, language });
        (await Save(8, "en")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Save(7, "ar")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Save(7, "en")).EnsureSuccessStatusCode();
        (await db.Players.AsNoTracking().SingleAsync(x => x.Id == 100)).Curriculum.Should().Be("IG");
        (await c.PatchAsJsonAsync("/api/v1/PlayerProfiles/me", new { grade = 8 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("IG")]
    [InlineData("British (IGCSE)")]
    public async Task British_profiles_see_the_new_name_and_keep_the_IG_key(string submitted)
    {
        using var f = new Fixture(); await f.SeedAsync();
        using var db = f.Context();
        var player = await db.Players.SingleAsync(x => x.Id == 100);
        player.Curriculum = "IG";
        player.Language = "en";
        player.Grade = 8;
        AddQuestion(db, "IG", 7);
        await db.SaveChangesAsync();
        using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        foreach (var path in new[] { Route, "/api/v1/Users/me/player-profile" })
        {
            var profile = (await c.GetFromJsonAsync<JsonElement>(path)).GetProperty("data");
            profile.GetProperty("curriculum").GetString().Should().Be("British (IGCSE)");
            if (path == Route) profile.GetProperty("requiresSetup").GetBoolean().Should().BeFalse();
        }
        var options = (await c.GetFromJsonAsync<JsonElement>("/api/v1/PlayerProfiles/setup-options")).GetProperty("data");
        options.GetProperty("educationOptions")[0].GetProperty("curriculum").GetString().Should().Be("British (IGCSE)");
        options.GetProperty("grades").EnumerateArray().Select(x => x.GetInt32()).Should().Equal(7, 8);
        var result = await c.PostAsJsonAsync(Route, new { nickname = "Explorer", grade = 7, curriculum = submitted, language = "en" });
        result.EnsureSuccessStatusCode();
        await db.Entry(player).ReloadAsync();
        player.Curriculum.Should().Be("IG");
        player.Grade.Should().Be(7);
    }

    [Fact]
    public async Task Completed_legacy_profiles_do_not_repeat_signup()
    {
        using var f = new Fixture(); await f.SeedAsync();
        using var db = f.Context();
        var p = await db.Players.SingleAsync(x => x.Id == 100);
        p.Curriculum = "DUMMY"; p.Language = "und"; p.Grade = 8;
        await db.SaveChangesAsync();
        using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        var data = (await c.GetFromJsonAsync<JsonElement>(Route)).GetProperty("data");
        data.GetProperty("requiresSetup").GetBoolean().Should().BeFalse();
        data.GetProperty("curriculum").GetString().Should().Be("DUMMY");
        data.GetProperty("grade").GetInt32().Should().Be(8);
        var options = (await c.GetFromJsonAsync<JsonElement>("/api/v1/PlayerProfiles/setup-options")).GetProperty("data");
        options.GetProperty("grades").EnumerateArray().Select(x => x.GetInt32()).Should().Contain(8);
        options.GetProperty("educationOptions")[0].GetProperty("curriculum").GetString().Should().Be("DUMMY");
        (await c.PostAsJsonAsync(Route, new { nickname = "Other", grade = 7, curriculum = "Event", language = "en" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Community_student_skips_setup_and_cannot_self_change_education(bool pending)
    {
        using var f = new Fixture(); await f.SeedAsync();
        using (var db = f.Context())
        {
            db.Communities.Add(new Community { Id = 1, Name = "School", Slug = "school" });
            db.Grades.Add(new Grade { Id = 1, CommunityId = 1, Name = "Grade 8", Value = 8 });
            db.Classes.Add(new Class { Id = 1, CommunityId = 1, GradeId = 1, Name = "A" });
            db.StudentLicenses.Add(new StudentLicense { Id = 1, CommunityId = 1, GradeId = 1, ClassId = 1, AssignedByUserId = 10, UserId = pending ? null : 10, PlayerProfileId = pending ? null : 100, Email = "current@example.com", Status = pending ? Domain.Enums.StudentLicenseStatus.Pending : Domain.Enums.StudentLicenseStatus.Active });
            await db.SaveChangesAsync();
        }
        using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        var data = (await c.GetFromJsonAsync<JsonElement>(Route)).GetProperty("data");
        data.GetProperty("isCommunityManaged").GetBoolean().Should().BeTrue();
        data.GetProperty("requiresSetup").GetBoolean().Should().BeFalse();
        (await c.PostAsJsonAsync(Route, Valid())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var verify = f.Context(); (await verify.Players.SingleAsync(x => x.Id == 100)).Name.Should().Be("Current");
    }

    [Fact]
    public async Task Anonymous_suspended_and_missing_profiles_are_denied()
    {
        using var f = new Fixture(); await f.SeedAsync(); using var c = f.Server.CreateClient();
        (await c.GetAsync(Route)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await c.GetAsync("/api/v1/PlayerProfiles/setup-options")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await c.PostAsJsonAsync(Route, Valid())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        c.DefaultRequestHeaders.Add("X-Test-User", "12");
        (await c.GetAsync(Route)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await c.PostAsJsonAsync(Route, Valid())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        c.DefaultRequestHeaders.Remove("X-Test-User"); c.DefaultRequestHeaders.Add("X-Test-User", "999");
        (await c.GetAsync(Route)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"nickname\":\"Test\",\"grade\":7,\"curriculum\":null,\"language\":\"English\"}")]
    [InlineData("{\"nickname\":42,\"grade\":7,\"curriculum\":\"IG\",\"language\":\"English\"}")]
    public async Task Missing_or_wrongly_typed_fields_return_bad_request(string json)
    {
        using var f = new Fixture(); await f.SeedAsync(); using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        using var body = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        (await c.PostAsync(Route, body)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Caller_identity_is_authoritative_and_nickname_is_trimmed_without_wallet_write()
    {
        using var f = new Fixture(); await f.SeedAsync(); using var c = f.Server.CreateClient(); c.DefaultRequestHeaders.Add("X-Test-User", "10");
        (await c.PostAsJsonAsync(Route, new { nickname = "  Star  ", grade = 7, curriculum = " Egyptian National ", language = "en", userId = 11, playerProfileId = 200, gold = 99999 })).EnsureSuccessStatusCode();
        using var db = f.Context();
        (await db.Players.SingleAsync(x => x.Id == 100)).Name.Should().Be("Star");
        (await db.Players.SingleAsync(x => x.Id == 100)).Gold.Should().Be(5);
        (await db.Players.SingleAsync(x => x.Id == 200)).Name.Should().Be("Other");
        (await c.PostAsJsonAsync(Route, Valid(new string('a', 101)))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.PostAsJsonAsync(Route, Valid("Bad\nName"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        public TestServer Server { get; }
        public Fixture()
        {
            _connection.Open();
            var users = new Mock<IUserService>();
            users.Setup(x => x.GetCurrentUser(It.IsAny<long>())).ReturnsAsync((long id) => new UserIdentityResponse { Id = id, IsSuspended = id == 12 });
            Server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
            {
                services.AddLogging(x => x.ClearProviders());
                services.AddControllers().AddApplicationPart(typeof(PlayerProfilesController).Assembly);
                services.AddApiVersioning(x => { x.DefaultApiVersion = new ApiVersion(1, 0); x.ApiVersionReader = new UrlSegmentApiVersionReader(); });
                services.AddApplicationServices(new ConfigurationBuilder().Build());
                services.AddScoped<ApplicationDbContext>(_ => Context());
                services.AddScoped<IPlayerRepository, PlayerRepository>();
                services.AddScoped<IQuestionDataService, QuestionDataService>();
                services.AddScoped(typeof(IBaseRepository<>), typeof(BaseRepository<>));
                services.AddSingleton(users.Object);
                services.AddAuthentication("TestPlayer").AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("TestPlayer", _ => { });
                services.AddAuthorization();
            }).Configure(app =>
            {
                app.UseMiddleware<GlobalExceptionHandler>(); app.UseRouting(); app.UseAuthentication(); app.UseAuthorization(); app.UseEndpoints(x => x.MapControllers());
            }));
        }
        public ApplicationDbContext Context() => new SqliteProfileContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        public async Task SeedAsync()
        {
            using var context = Context(); await context.Database.EnsureCreatedAsync();
            context.Users.AddRange(new User { Id = 10, Name = "Current", UserName = "current@example.com", Email = "current@example.com" }, new User { Id = 11, Name = "Other", UserName = "other@example.com", Email = "other@example.com" });
            context.Players.AddRange(
                new Player { Id = 100, UserId = 10, Name = "Current", Email = "current@example.com", AvatarUrl = "legacy.png", Age = 9, Gold = 5, Experience = 50 },
                new Player { Id = 200, UserId = 11, Name = "Other", Email = "other@example.com" });
            AddQuestion(context, "Eg National", 7);
            await context.SaveChangesAsync();
        }
        public void Dispose() { Server.Dispose(); _connection.Dispose(); }
    }

    private sealed class SqliteProfileContext : ApplicationDbContext
    {
        public SqliteProfileContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(x => x.GetProperties()))
                if (property.GetDefaultValueSql() == "CURRENT_TIMESTAMP(6)") property.SetDefaultValueSql("CURRENT_TIMESTAMP");
        }
    }

    private sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder) : base(options, logger, encoder) { }
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!long.TryParse(Request.Headers["X-Test-User"], out var id)) return Task.FromResult(AuthenticateResult.NoResult());
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("userId", id.ToString()) }, Scheme.Name)), Scheme.Name)));
        }
    }
}
