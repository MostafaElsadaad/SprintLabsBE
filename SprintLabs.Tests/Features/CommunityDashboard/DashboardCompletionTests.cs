using System.Net;
using Application.Features.CommunityDashboard.Common;
using Application.Features.CommunityDashboard.MatchReports;
using Application.Features.CommunityDashboard.MatchReportDetail;
using Application.Features.CommunityDashboard.MatchAnswers;
using Application.Features.LiveGames.Common;
using Domain.Enums;
using Domain.Models;
using Domain.Services;
using FluentAssertions;
using Moq;
using Shared.Exceptions;
using Match = Domain.Models.Match;

namespace Compass.Tests.Features.CommunityDashboard;

public class DashboardCompletionTests
{
    [Fact]
    public async Task Reports_metrics_and_participant_reads_are_class_and_school_scoped()
    {
        using var f = new DashboardFixture(); await f.SeedAsync();
        var now = DateTime.UtcNow;
        f.Context.Matches.Add(new Match { Id = 10, MatchCode = "QA-ONE", CommunityId = 1,
            StartedAt = now.AddHours(-1), EndedAt = now, CompletedAt = now, Status = MatchStatus.Completed,
            MatchPlayers = new List<MatchPlayer> {
                new() { PlayerProfileId = 1, CommunityId = 1, Position = 1, CorrectAnswers = 2, WrongAnswers = 1 },
                new() { PlayerProfileId = 2, CommunityId = 1, Position = 2, CorrectAnswers = 1, WrongAnswers = 2 } } });
        f.Context.Matches.Add(new Match { Id = 11, MatchCode = "FOREIGN", CommunityId = 2,
            StartedAt = now.AddHours(-1), EndedAt = now, CompletedAt = now, Status = MatchStatus.Completed,
            MatchPlayers = new List<MatchPlayer> {new() {PlayerProfileId = 3, CommunityId = 2, CorrectAnswers = 999}} });
        await f.Context.SaveChangesAsync();
        var handler = new MatchReportsQueryHandler(f.Authorization, f.Gameplay);
        var teacher = await handler.Handle(new() { UserId = 20 }, default);
        teacher.Items.Should().ContainSingle();
        teacher.Items[0].ParticipantsCount.Should().Be(1);
        teacher.Items[0].Accuracy.Should().Be(66.67m);
        teacher.Items[0].ParticipationHours.Should().Be(1);
        var owner = await handler.Handle(new() { UserId = 10 }, default);
        owner.Items.Single().ParticipantsCount.Should().Be(2);
        var detail = new MatchReportDetailQueryHandler(f.Authorization, f.Gameplay);
        (await detail.Handle(new() {UserId = 20, MatchId = 10}, default)).Select(x => x.PlayerId).Should().Equal(1);
        var denied = () => detail.Handle(new() {UserId = 20, MatchId = 11}, default);
        (await denied.Should().ThrowAsync<GenericException>()).Which.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var answers = new Mock<IQuestionDataService>(MockBehavior.Strict);
        var forbidden = () => new MatchAnswersQueryHandler(f.Authorization,f.Gameplay,answers.Object)
            .Handle(new() {UserId = 20,MatchId = 10,PlayerId = 2},default);
        (await forbidden.Should().ThrowAsync<GenericException>()).Which.StatusCode.Should().Be(HttpStatusCode.NotFound);
        answers.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Coordinator_has_school_class_scope_but_does_not_gain_owner_management_rights()
    {
        using var f = new DashboardFixture(); await f.SeedAsync();
        f.Context.CommunityUsers.Single(x => x.UserId == 21).TeacherTitle = "ACADEMIC_COORDINATOR";
        await f.Context.SaveChangesAsync();
        var scope = await f.Authorization.ResolveAsync(21,false,default);
        scope.IsCoordinator.Should().BeTrue();
        scope.ClassIds.Should().BeEquivalentTo(new long[] {1,2});
        var ownerOperation = () => f.Authorization.ResolveAsync(21,true,default);
        (await ownerOperation.Should().ThrowAsync<GenericException>()).Which.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var access = new LiveGameAuthorization(f.Users.Object,f.Authorization,f.Repo<Class>());
        await access.ValidateClassAsync(21,2,8,default);
        var foreign = () => access.ValidateClassAsync(21,3,7,default);
        (await foreign.Should().ThrowAsync<GenericException>()).Which.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var teacher = () => access.ValidateClassAsync(20,2,8,default);
        (await teacher.Should().ThrowAsync<GenericException>()).Which.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var noClass = () => access.ValidateClassAsync(20,null,7,default);
        (await noClass.Should().ThrowAsync<GenericException>()).Which.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        f.Context.LiveGames.AddRange(new LiveGame {Code="ONE",Title="One",Curriculum="IG",Grade=7,ClassId=1,CreatedByUserId=20},
            new LiveGame {Code="TWO",Title="Two",Curriculum="IG",Grade=8,ClassId=2,CreatedByUserId=21},
            new LiveGame {Code="OPEN",Title="Open",Curriculum="IG",Grade=7,CreatedByUserId=10});
        await f.Context.SaveChangesAsync();
        (await access.VisibleAsync(20,f.Repo<LiveGame>().AsQueryable(),default)).Select(x => x.Code).Should().Equal("ONE");
        (await access.VisibleAsync(21,f.Repo<LiveGame>().AsQueryable(),default)).Count().Should().Be(2);
        f.Context.CommunityUsers.Single(x => x.UserId == 21).TeacherTitle = "TEACHER";
        await f.Context.SaveChangesAsync();
        (await f.Authorization.ResolveAsync(21,false,default)).ClassIds.Should().Equal(1);
    }
}
