using MediatR;
using Shared.Responses;

namespace Application.Features.CommunityDashboard.MatchReports;

public class MatchReportsQuery : IRequest<ProgressionPage<MatchReportDto>>
{
    [System.Text.Json.Serialization.JsonIgnore] public long UserId { get; set; }
    public long? ClassId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
