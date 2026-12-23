using Domain.Enums;
using Domain.Models;

using Infrastructure.Seed;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.DataAccess
{
    public class ApplicationDbContext : IdentityDbContext<User, IdentityRole<long>, long>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<QuestionsJson> Questions { get; set; }
        public DbSet<Player> Players { get; set; }   // ✅ INSIDE the class
        public DbSet<Community> Communities { get; set; }
        public DbSet<CommunityUser> CommunityUsers { get; set; }
        public DbSet<CommunityLicense> CommunityLicenses { get; set; }
        public DbSet<Grade> Grades { get; set; }
        public DbSet<Class> Classes { get; set; }
        public DbSet<StudentLicense> StudentLicenses { get; set; }
        public DbSet<Match> Matches { get; set; }
        public DbSet<MatchPlayer> MatchPlayers { get; set; }
        public DbSet<MatchQuestionResult> MatchQuestionResults { get; set; }
        public DbSet<MatchRewardResult> MatchRewardResults { get; set; }
        public DbSet<MatchHistoryOutboxMessage> MatchHistoryOutboxMessages { get; set; }
        public DbSet<PlayerXpLog> PlayerXpLogs { get; set; }
        public DbSet<PlayerRankLog> PlayerRankLogs { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<TeacherInvitation> TeacherInvitations { get; set; }
        public DbSet<TeacherClassAssignment> TeacherClassAssignments { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<StaffActivity> StaffActivities { get; set; }

        public DbSet<MissionTemplate> MissionTemplates { get; set; }
        public DbSet<MissionReward> MissionRewards { get; set; }
        public DbSet<MissionActivation> MissionActivations { get; set; }
        public DbSet<MissionActivationItem> MissionActivationItems { get; set; }
        public DbSet<PlayerMissionAssignment> PlayerMissionAssignments { get; set; }
        public DbSet<PlayerMission> PlayerMissions { get; set; }
        public DbSet<MissionEventLog> MissionEventLogs { get; set; }
        public DbSet<MissionClaimLog> MissionClaimLogs { get; set; }
        public DbSet<ShopProduct> ShopProducts { get; set; }
        public DbSet<Item> Items { get; set; }
        public DbSet<BoxRewardEntry> BoxRewardEntries { get; set; }
        public DbSet<PlayerInventoryItem> PlayerInventoryItems { get; set; }
        public DbSet<LiveGame> LiveGames { get; set; }
        public DbSet<TeacherQuestion> TeacherQuestions { get; set; }
        public DbSet<LiveGameQuestionSet> LiveGameQuestionSets { get; set; }
        public DbSet<CrystalMessage> CrystalMessages { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            MatchHistoryOutboxModelConfiguration.Configure(modelBuilder);
            MissionModelConfiguration.Configure(modelBuilder);
            CatalogModelConfiguration.Configure(modelBuilder);
            ShopModelConfiguration.Configure(modelBuilder);
            QuestionDataModelConfiguration.Configure(modelBuilder, Database.IsMySql());
            modelBuilder.Entity<CrystalMessage>(e =>
            {
                e.Property(x => x.EventKey).IsRequired().HasMaxLength(64);
                e.Property(x => x.EnglishText).IsRequired().HasMaxLength(500);
                e.Property(x => x.ArabicText).IsRequired().HasMaxLength(500);
            });
            modelBuilder.Entity<TeacherQuestion>(e =>
            {
                e.Property(x => x.Curriculum).IsRequired().HasMaxLength(120);
                e.Property(x => x.Subject).IsRequired().HasMaxLength(120);
                e.Property(x => x.QuestionType).IsRequired().HasMaxLength(32);
                e.Property(x => x.QuestionText).IsRequired().HasColumnType("longtext");
                e.Property(x => x.ThinkingSkill).HasMaxLength(32);
                e.Property(x => x.PayloadJson).IsRequired().HasColumnType("longtext");
                e.HasIndex(x => x.QuestionId).IsUnique();
                e.HasIndex(x => new { x.OwnerUserId, x.Grade, x.Unit, x.Lesson });
                e.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<LiveGameQuestionSet>(e =>
            {
                e.Property(x => x.Name).IsRequired().HasMaxLength(100);
                e.Property(x => x.Curriculum).IsRequired().HasMaxLength(64);
                e.Property(x => x.Subject).HasMaxLength(64);
                e.Property(x => x.QuestionsJson).IsRequired().HasColumnType("longtext");
                e.Property(x => x.ScopeJson).HasColumnType("longtext");
                e.HasIndex(x => new { x.OwnerUserId, x.UpdatedAt });
                e.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<LiveGame>(e =>
            {
                e.Property(x => x.Code).IsRequired().HasMaxLength(8);
                e.Property(x => x.Title).IsRequired().HasMaxLength(100);
                e.Property(x => x.Curriculum).IsRequired().HasMaxLength(64);
                e.Property(x => x.Subject).HasMaxLength(64);
                e.Property(x => x.Language).HasMaxLength(16);
                e.Property(x => x.ResultJson).HasColumnType("longtext");
                e.Property(x => x.QuestionsJson).HasColumnType("longtext");
                e.Property(x => x.ScopeJson).HasColumnType("longtext");
                e.HasIndex(x => new { x.Code, x.Status });
                e.HasOne(x => x.Class).WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(x => new { x.ClassId, x.CreatedAt });
                e.HasIndex(x => x.CreatedAt);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CommunityUser>().Property(x => x.TeacherTitle).IsRequired().HasMaxLength(32).HasDefaultValue("TEACHER");
            modelBuilder.Entity<Notification>(e =>
            {
                e.Property(x => x.Title).IsRequired().HasMaxLength(200);
                e.Property(x => x.Body).IsRequired().HasMaxLength(4000);
                e.HasIndex(x => new { x.CommunityId, x.RecipientUserId, x.CreatedAt });
                e.HasOne<Community>().WithMany().HasForeignKey(x => x.CommunityId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.SenderUserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<StaffActivity>(e =>
            {
                e.Property(x => x.Label).IsRequired().HasMaxLength(200);
                e.HasIndex(x => new { x.CommunityId, x.TeacherUserId, x.CreatedAt });
                e.HasOne<Community>().WithMany().HasForeignKey(x => x.CommunityId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.TeacherUserId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<QuestionsJson>().HasData(QuestionsJsonSeeder.Seed());
            modelBuilder.Entity<QuestionsJson>(e =>
            {
                e.ToTable("LegacyQuestionPacks");
                e.Property(x => x.Grade).IsRequired();
                e.Property(x => x.CreatedAt).IsRequired();
                e.Property(x => x.PayloadJson).IsRequired();

                e.HasIndex(x => x.Grade).IsUnique();

                e.HasIndex(x => new { x.Grade, x.Assignment });
            });

            // ✅ Player config INSIDE OnModelCreating
            modelBuilder.Entity<PlayerEducationOption>(e =>
            {
                e.ToTable("PlayerEducationOptions");
                e.HasKey(x => new { x.Curriculum, x.Language });
                e.Property(x => x.Curriculum).HasMaxLength(120);
                e.Property(x => x.Language).HasMaxLength(40);
                e.HasData(
                    new PlayerEducationOption { Curriculum = "Egyptian National", Language = "English" },
                    new PlayerEducationOption { Curriculum = "Egyptian National", Language = "Arabic" },
                    new PlayerEducationOption { Curriculum = "IG", Language = "English" });
            });

            modelBuilder.Entity<Player>(e =>
            {
                e.Property(x => x.GoogleId)
                    .HasMaxLength(128);

                e.Property(x => x.Email)
                    .IsRequired()
                    .HasMaxLength(256);

                e.Property(x => x.Name)
                    .IsRequired()
                    .HasMaxLength(100);

                e.Property(x => x.Curriculum).HasMaxLength(120);
                e.Property(x => x.Language).HasMaxLength(40);

                e.Property(x => x.AvatarUrl)
                    .HasMaxLength(500);

                e.Property(x => x.AvatarAssetPath)
                    .HasMaxLength(512);

                e.Property(x => x.ProfilePictureAssetPath)
                    .HasMaxLength(512);

                e.Property(x => x.Grade)
                    .HasMaxLength(20);

                e.Property(x => x.SchoolName)
                    .HasMaxLength(200);

                e.HasIndex(x => x.Email).IsUnique();
                e.HasIndex(x => x.GoogleId).IsUnique();
                e.HasIndex(x => x.UserId).IsUnique();

                e.Property(x => x.Gold).HasDefaultValue(0);
                e.Property(x => x.Experience).HasDefaultValue(0);
                e.Property(x => x.Level).HasDefaultValue(1);
                e.Property(x => x.Rp).HasDefaultValue(0);
                e.Property(x => x.RankTier).HasDefaultValue(RankTier.Student);
                e.Property(x => x.HighestRankTier).HasDefaultValue(RankTier.Student);
                e.Property(x => x.TotalMatches).HasDefaultValue(0);
                e.Property(x => x.TotalWins).HasDefaultValue(0);
                e.Property(x => x.CreatedAt).IsRequired();

                e.HasIndex(x => x.Rp);
                e.HasIndex(x => x.RankTier);
                e.HasIndex(x => x.Level);
                e.HasIndex(x => x.Experience);
                e.HasIndex(x => x.TotalWins);
            });

            modelBuilder.Entity<User>(e =>
            {
                e.Property(x => x.GoogleId)
                    .HasMaxLength(128);

                e.Property(x => x.FirebaseUid)
                    .HasMaxLength(128);

                e.Property(x => x.Email)
                    .IsRequired()
                    .HasMaxLength(256);

                e.Property(x => x.Name)
                    .IsRequired()
                    .HasMaxLength(100);

                e.Property(x => x.AvatarUrl)
                    .HasMaxLength(500);

                e.Property(x => x.IsPlatformAdmin)
                    .HasDefaultValue(false);

                e.Property(x => x.IsTeacherAccount)
                    .HasDefaultValue(false);

                e.Property(x => x.LastConfirmationEmailSentAt);
                e.Property(x => x.LastPasswordResetEmailSentAt);

                e.Property(x => x.EmailConfirmed)
                    .HasDefaultValue(false);

                e.Property(x => x.LockoutEnabled)
                    .HasDefaultValue(true);

                e.Property(x => x.AccessFailedCount)
                    .HasDefaultValue(0);

                e.Property(x => x.Status)
                    .IsRequired()
                    .HasDefaultValue(UserStatus.Active);

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.Email).IsUnique();
                e.HasIndex(x => x.NormalizedEmail).IsUnique();
                e.HasIndex(x => x.GoogleId);
                e.HasIndex(x => x.FirebaseUid).IsUnique();

                e.HasOne(x => x.Player)
                    .WithOne()
                    .HasForeignKey<Player>(x => x.UserId)
                    .OnDelete(DeleteBehavior.SetNull);

                e.Ignore(u => u.PhoneNumber)
                    .Ignore(u => u.PhoneNumberConfirmed)
                    .Ignore(u => u.TwoFactorEnabled);
            });

            modelBuilder.Entity<RefreshToken>(e =>
            {
                e.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
                e.Property(x => x.ReplacedByTokenHash).HasMaxLength(64);
                e.Property(x => x.CreatedByIp).HasMaxLength(64);
                e.Property(x => x.RevokedByIp).HasMaxLength(64);
                e.Property(x => x.ExpiresAt).IsRequired();
                e.Property(x => x.CreatedAt).IsRequired();
                e.HasIndex(x => x.TokenHash).IsUnique();
                e.HasIndex(x => x.UserId);
                e.HasIndex(x => new { x.UserId, x.RevokedAt, x.ExpiresAt });
                e.HasOne<User>()
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TeacherInvitation>(e =>
            {
                e.Property(x => x.InvitedEmail).IsRequired().HasMaxLength(256);
                e.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
                e.Property(x => x.ExpiresAt).IsRequired();
                e.Property(x => x.CreatedAt).IsRequired();
                e.HasIndex(x => x.TokenHash).IsUnique();
                e.HasIndex(x => x.CommunityUserId);
                e.HasIndex(x => new { x.CommunityUserId, x.RevokedAt, x.ExpiresAt });
                e.HasIndex(x => new { x.CommunityUserId, x.AcceptedAt, x.RevokedAt, x.ExpiresAt });
                e.HasOne(x => x.CommunityUser)
                    .WithMany()
                    .HasForeignKey(x => x.CommunityUserId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne<User>()
                    .WithMany()
                    .HasForeignKey(x => x.CreatedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Community>(e =>
            {
                e.Property(x => x.TermName).HasMaxLength(100);
                e.Property(x => x.TermStartDate).HasColumnType("date");
                e.Property(x => x.TermEndDate).HasColumnType("date");
                e.ToTable(t => t.HasCheckConstraint("CK_Communities_TermDates",
                    "(`TermName` IS NULL AND `TermStartDate` IS NULL AND `TermEndDate` IS NULL) OR " +
                    "(`TermName` IS NOT NULL AND LENGTH(TRIM(`TermName`)) > 0 AND `TermStartDate` IS NOT NULL AND `TermEndDate` IS NOT NULL AND " +
                    "`TermStartDate` >= '1000-01-01' AND `TermEndDate` >= `TermStartDate` AND `TermEndDate` < '9999-12-31')"));
                e.Property(x => x.Name)
                    .IsRequired()
                    .HasMaxLength(200);

                e.Property(x => x.Slug)
                    .IsRequired()
                    .HasMaxLength(120);

                e.Property(x => x.Status)
                    .IsRequired()
                    .HasDefaultValue(CommunityStatus.Active);

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.Slug).IsUnique();

                e.HasMany(x => x.CommunityUsers)
                    .WithOne(x => x.Community)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasMany(x => x.Grades)
                    .WithOne(x => x.Community)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasMany(x => x.Classes)
                    .WithOne(x => x.Community)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasMany(x => x.StudentLicenses)
                    .WithOne(x => x.Community)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(x => x.License)
                    .WithOne(x => x.Community)
                    .HasForeignKey<CommunityLicense>(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<CommunityUser>(e =>
            {
                e.Property(x => x.Role)
                    .IsRequired();

                e.Property(x => x.Status)
                    .IsRequired()
                    .HasDefaultValue(CommunityUserStatus.Active);

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => new { x.CommunityId, x.UserId }).IsUnique();
                e.HasIndex(x => x.UserId);
                e.HasIndex(x => new { x.UserId, x.Role, x.Status, x.CommunityId });

                e.HasOne<User>()
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CommunityLicense>(e =>
            {
                e.Property(x => x.MaxStudents).HasDefaultValue(0);
                e.Property(x => x.UsedStudents).HasDefaultValue(0);
                e.Property(x => x.MaxTeachers).HasDefaultValue(0);
                e.Property(x => x.UsedTeachers).HasDefaultValue(0);
                e.Property(x => x.StudentEmailChangeLimit).HasDefaultValue(0);

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.CommunityId).IsUnique();
            });

            modelBuilder.Entity<Grade>(e =>
            {
                e.Property(x => x.Value);

                e.Property(x => x.Name)
                    .IsRequired()
                    .HasMaxLength(120);

                e.Property(x => x.SortOrder)
                    .IsRequired();

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.CommunityId);
                e.HasIndex(x => new { x.CommunityId, x.SortOrder });
                e.HasIndex(x => new { x.CommunityId, x.Value }).IsUnique();
                e.ToTable(table => table.HasCheckConstraint(
                    "CK_Grades_Value_Supported",
                    "`Value` IS NULL OR `Value` IN (7, 8, 9, 10, 11, 12)"));
            });

            modelBuilder.Entity<Class>(e =>
            {
                e.Property(x => x.Name)
                    .IsRequired()
                    .HasMaxLength(120);

                e.Property(x => x.Status)
                    .IsRequired()
                    .HasDefaultValue(ClassStatus.Active);

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.CommunityId);
                e.HasIndex(x => x.GradeId);
                e.HasIndex(x => new { x.CommunityId, x.Status });

                e.HasOne(x => x.Grade)
                    .WithMany(x => x.Classes)
                    .HasForeignKey(x => x.GradeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<StudentLicense>(e =>
            {
                e.Property(x => x.Email)
                    .IsRequired()
                    .HasMaxLength(256);

                e.Property(x => x.Status)
                    .IsRequired()
                    .HasDefaultValue(StudentLicenseStatus.Pending);

                e.Property(x => x.EmailChangeCount)
                    .HasDefaultValue(0);

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.CommunityId);
                e.HasIndex(x => new { x.CommunityId, x.Email, x.Status });
                e.HasIndex(x => new { x.CommunityId, x.Status });
                e.HasIndex(x => new { x.CommunityId, x.GradeId });
                e.HasIndex(x => new { x.CommunityId, x.ClassId });
                e.HasIndex(x => x.UserId);
                e.HasIndex(x => x.PlayerProfileId);

                e.HasOne(x => x.Grade)
                    .WithMany()
                    .HasForeignKey(x => x.GradeId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Class)
                    .WithMany()
                    .HasForeignKey(x => x.ClassId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne<User>()
                    .WithMany()
                    .HasForeignKey(x => x.AssignedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne<User>()
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.SetNull);

                e.HasOne<Player>()
                    .WithMany()
                    .HasForeignKey(x => x.PlayerProfileId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<TeacherClassAssignment>(e =>
            {
                e.Property(x => x.CreatedAt).IsRequired().HasDefaultValueSql("CURRENT_TIMESTAMP(6)");
                e.HasIndex(x => new { x.TeacherUserId, x.ClassId }).IsUnique();
                e.HasIndex(x => x.ClassId);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.TeacherUserId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Class).WithMany(x => x.TeacherClassAssignments).HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Match>(e =>
            {
                e.Property(x => x.MatchCode)
                    .IsRequired()
                    .HasMaxLength(64);

                e.Property(x => x.MirrorRoomId)
                    .HasMaxLength(128);

                e.Property(x => x.MatchType)
                    .IsRequired();

                e.Property(x => x.Status)
                    .IsRequired()
                    .HasDefaultValue(MatchStatus.Created);

                e.Property(x => x.StartedAt)
                    .IsRequired();

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.MatchCode).IsUnique();
                e.HasIndex(x => x.MirrorRoomId);
                e.HasIndex(x => x.CommunityId);
                e.HasIndex(x => x.Status);
                e.HasIndex(x => x.CompletedAt);

                e.HasOne(x => x.Community)
                    .WithMany(x => x.Matches)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<MatchPlayer>(e =>
            {
                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.MatchId);
                e.HasIndex(x => x.PlayerProfileId);
                e.HasIndex(x => x.CommunityId);
                e.HasIndex(x => new { x.MatchId, x.PlayerProfileId }).IsUnique();

                e.HasOne(x => x.Match)
                    .WithMany(x => x.MatchPlayers)
                    .HasForeignKey(x => x.MatchId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.PlayerProfile)
                    .WithMany(x => x.MatchPlayers)
                    .HasForeignKey(x => x.PlayerProfileId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Community)
                    .WithMany(x => x.MatchPlayers)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<MatchQuestionResult>(e =>
            {
                e.HasIndex(x => new { x.MatchId, x.PlayerProfileId, x.Sequence });
                e.Property(x => x.QuestionType)
                    .IsRequired()
                    .HasMaxLength(64);

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.MatchId);
                e.HasIndex(x => x.PlayerProfileId);
                e.HasIndex(x => x.QuestionId);

                e.HasOne(x => x.Match)
                    .WithMany(x => x.MatchQuestionResults)
                    .HasForeignKey(x => x.MatchId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.PlayerProfile)
                    .WithMany(x => x.MatchQuestionResults)
                    .HasForeignKey(x => x.PlayerProfileId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<MatchRewardResult>(e =>
            {
                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.MatchId);
                e.HasIndex(x => x.PlayerProfileId);
                e.HasIndex(x => x.CommunityId);
                e.HasIndex(x => new { x.MatchId, x.PlayerProfileId }).IsUnique();

                e.HasOne(x => x.Match)
                    .WithMany(x => x.MatchRewardResults)
                    .HasForeignKey(x => x.MatchId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.PlayerProfile)
                    .WithMany(x => x.MatchRewardResults)
                    .HasForeignKey(x => x.PlayerProfileId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Community)
                    .WithMany(x => x.MatchRewardResults)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PlayerXpLog>(e =>
            {
                e.Property(x => x.SourceType)
                    .IsRequired();

                e.Property(x => x.Multiplier)
                    .HasPrecision(10, 4);

                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.PlayerProfileId);
                e.HasIndex(x => x.CommunityId);
                e.HasIndex(x => x.SourceType);
                e.HasIndex(x => x.CreatedAt);

                e.HasOne(x => x.PlayerProfile)
                    .WithMany(x => x.PlayerXpLogs)
                    .HasForeignKey(x => x.PlayerProfileId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Community)
                    .WithMany(x => x.PlayerXpLogs)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PlayerRankLog>(e =>
            {
                e.Property(x => x.CreatedAt)
                    .IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");

                e.HasIndex(x => x.PlayerProfileId);
                e.HasIndex(x => x.CommunityId);
                e.HasIndex(x => x.MatchId);
                e.HasIndex(x => x.CreatedAt);

                e.HasOne(x => x.PlayerProfile)
                    .WithMany(x => x.PlayerRankLogs)
                    .HasForeignKey(x => x.PlayerProfileId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Community)
                    .WithMany(x => x.PlayerRankLogs)
                    .HasForeignKey(x => x.CommunityId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Match)
                    .WithMany()
                    .HasForeignKey(x => x.MatchId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var tableName = entityType.GetTableName();
                if (tableName != null)
                {
                    entityType.SetTableName(tableName.Replace("AspNet", ""));
                }
            }
        }
    }
}
