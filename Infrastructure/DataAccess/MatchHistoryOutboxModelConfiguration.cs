using Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.DataAccess;

internal static class MatchHistoryOutboxModelConfiguration
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<MatchHistoryOutboxMessage>(entity =>
        {
            entity.Property(x => x.Id).HasMaxLength(36);
            entity.Property(x => x.PayloadJson).IsRequired().HasColumnType("longtext");
            entity.Property(x => x.LeaseId).HasMaxLength(36);
            entity.Property(x => x.LastFailureType).HasMaxLength(128);
            entity.HasIndex(x => new { x.MatchId, x.PlayerProfileId }).IsUnique();
            entity.HasIndex(x => new { x.PublishedAtUtc, x.NextAttemptAtUtc, x.LeaseUntilUtc });
            entity.HasOne<Match>().WithMany().HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerProfileId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
