using Application.Features.CrystalMessages.Common;
using Domain.Models;
using Domain.Repositories;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.CrystalMessages.GetCrystalMessages;

public sealed class GetCrystalMessagesQueryHandler(IBaseRepository<CrystalMessage> messages)
    : IRequestHandler<GetCrystalMessagesQuery, CrystalMessageDto[]>
{
    public Task<CrystalMessageDto[]> Handle(GetCrystalMessagesQuery request, CancellationToken cancellationToken) =>
        messages.AsQueryable().AsNoTracking().OrderBy(message => message.EventKey).ThenBy(message => message.Id)
            .Select(message => new CrystalMessageDto(message.Id, message.EventKey, message.EnglishText, message.ArabicText))
            .ToArrayAsync(cancellationToken);
}
