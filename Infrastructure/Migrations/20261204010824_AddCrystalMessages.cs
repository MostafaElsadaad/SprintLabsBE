using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCrystalMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CrystalMessages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EventKey = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EnglishText = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ArabicText = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrystalMessages", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            // Crystal Messages.xlsx, rows 2-24, followed by the existing HUD and notification messages.
            // This one-time import leaves later admin deletions intact.
            migrationBuilder.InsertData(
                table: "CrystalMessages",
                columns: new[] { "Id", "EventKey", "EnglishText", "ArabicText" },
                values: new object[,]
                {
                    { 1L, "Activation", "Tap me to roll a number!", "اضغط عليا عشان تاخد رقم" },
                    { 2L, "PowerUpTime", "Power-up time.. use yours now or wait to see who use theirs!", "وقت القدرات.. استعمل قدراتك او استني حد يستعمل القدرة اللي عنده" },
                    { 3L, "WaitingMovement", "Hold tight, waiting for everyone else to make their move.", "لحظه نستنى الباقي يتحرك" },
                    { 4L, "LowRoll", "Hey, better than nothing!", "الحمدلله رضا" },
                    { 5L, "LowRoll", "Looks like we're not getting anywhere today.", "شكلنا مش هنوصل النهارده" },
                    { 6L, "HighRoll", "Oh yeah, you're on fire!", "ايوه ياعم والعة معاك" },
                    { 7L, "HighRoll", "Did you hog all the luck today or what?", "انت واخد الحظ كله النهارده ولا ايه" },
                    { 8L, "CorrectAnswer", "Crushed it! Right answer right when it counts.", "جامد أوي، الإجابة الصح في الوقت الصح" },
                    { 9L, "CorrectAnswer", "That's what I'm talking about, keep 'em coming!", "أيوة كده ادينى" },
                    { 10L, "CorrectAnswer", "Spot on!", "صح جدًا" },
                    { 11L, "IncorrectAnswer", "No sweat, shake it off.", "ولا يهمك حصل خير" },
                    { 12L, "IncorrectAnswer", "Happens to the best of us, no biggie.", "بتحصل مش مشكلة" },
                    { 13L, "CorrectStreak", "Someone's been studying, huh?", "شكلك مذاكر ولا ايه" },
                    { 14L, "CorrectStreak", "Look at the big brain over here!", "ده أنت دحيح بقى" },
                    { 15L, "IncorrectStreak", "So, planning on getting anything right today?", "طب ايه مش ناوي تجاوب حاجة صح النهارده؟" },
                    { 16L, "IncorrectStreak", "Maybe call it quits on the game, go hit the books, and come back?", "انا بقول كفاية لعب كده وتروح تذاكر وتيجي" },
                    { 17L, "MonsterWon", "Absolute legend!", "عالمي والله" },
                    { 18L, "MonsterWon", "Way to go!", "عاش اوي" },
                    { 19L, "MonsterWon", "Way to go, champ!", "عاش اوي يا نجم" },
                    { 20L, "SmallCatLost", "You really let that goofy little cat beat you? Eh, shake it off.", "بقي القطة العبيطه ديه تهزمك؟ يلا مش مشكلة" },
                    { 21L, "MonsterLost", "No biggie, you'll get 'em next time.", "مش مشكلة متعوضة" },
                    { 22L, "MonsterLost", "All good, as long as you had fun!", "مش مشكلة أهم حاجة اللعبة الحلوة" },
                    { 23L, "MineEarned", "You won a Mine power-up! Plant a trap for the other players to step into.", "كسبت قدرة تقدر تستخدمها في انك تحط لغم يقع فيه اللاعبين التانيين" },
                    { 24L, "MineUse", "Pick a spot to plant your mine.", "اختار مكان تحط فيه اللغم بتاعك" },
                    { 25L, "SkipEarned", "Sweet! You unlocked a Skip power-up, pick someone to freeze on their next turn.", "جامد اوي كسبت قدرة تخليك تختار حد توقفه عن الحركة الدور الجاي" },
                    { 26L, "SkipUse", "Pick someone to skip on their next turn.", "اختار حد توقفه عن الحركة الدور الجاي" },
                    { 27L, "SkipUsed", "{actor} froze {target}'s turn!", "{actor} وقف {target} عن الحركة" },
                    { 28L, "BecameFirst", "Killing it.. you're in 1st place now!", "جامد اوي.. بقيت في المركز الأول!" },
                    { 29L, "BecameFirst", "You're in 1st place!!! Bet they're so salty right now.", "انت المركز الأول!!! تلاقيهم متغاظين منك دلوقتي" },
                    { 30L, "Overtook", "On a roll! You just climbed to {rank} place.", "ولعانة انت بقيت في المركز {rank} دلوقتي" },
                    { 31L, "Overtaken", "Wake up, buddy! People are blowing right past you.", "اصحى معايا ياعم الناس عماله تسبقك" },
                    { 32L, "Overtaken", "Helloooo? You're dropping down the leaderboard, are you even paying attention?", "الوووو انت بترجع في المراكز انت واخد بالك ولا ايه" },
                    { 33L, "LateLastIncorrect", "Don't sweat it, doesn't matter much anyway.. you're already toast.", "متقلقش مش فارقة كتير انت كده كده ضايع" },
                    { 34L, "LateFirstCorrect", "Leave some for the rest of us! How are you this good?!", "سيب حاجة للي معاك طب ايه الجمدان ده كله" },
                    { 35L, "LateFirstIncorrect", "Doesn't really matter, you've basically won this anyway.", "مش فارقة كتير انت كده كده كسبان" },
                    { 36L, "AnotherPlayerAnsweredText", "Another player answered correctly first.", "لاعب آخر أجاب قبلك." },
                    { 37L, "PowerUpTakenText", "PowerUp taken by another player.", "لاعب آخر أخذ القدرة." },
                    { 38L, "ShieldPlayer Swaping", "Shield protected you from PlayerSwaping.", "الدرع حماك من تبديل الأماكن." },
                    { 39L, "ShieldSkip Turn", "Shield protected you from SkipTurn.", "الدرع حماك من إلغاء الدور." },
                    { 40L, "ShieldMoving Back", "Shield protected you from MovingBack.", "الدرع حماك من الرجوع للوراء." },
                    { 41L, "ShieldSlow Move", "Shield protected you from SlowMove.", "الدرع حماك من الحركة البطيئة." },
                    { 42L, "ShieldPlayer", "Shield protected the player.", "الدرع حمى اللاعب." },
                    { 43L, "FogText", "Fog will hide the map.", "الضباب سيخفي الخريطة." },
                    { 44L, "SwapPlayerText", "Swap powerup activated. Tap a player to swap!", "تم تفعيل تبديل الأماكن. اختر لاعبا لتبديل الأماكن معه." },
                    { 45L, "DoubleXPPowerUpText", "You will gain double XP.", "ستحصل على ضعف النقاط." },
                    { 46L, "PlayerSwapPowerUpText", "Used PlayerSwap PowerUp.", "تم استخدام تبديل الأماكن." },
                    { 47L, "LandMinePlantedText", "LandMine planted.", "تم زرع اللغم." },
                    { 48L, "PlayerSkipPowerUpText", "Used SkipPlayer PowerUp.", "تم استخدام إلغاء الدور." },
                    { 49L, "TimePowerUpText", "You will have more time to answer next question.", "لديك وقت إضافي للسؤال القادم." },
                    { 50L, "EasyPowerUpText", "You will be given a hint next question.", "ستحصل على تلميح في السؤال القادم." },
                    { 51L, "NoMoveText", "You won't be able to move this round.", "لا يمكنك التحرك في هذا الدور." },
                    { 52L, "MoveBackText", "You will move back.", "سترجع إلى الوراء." },
                    { 53L, "SlowMoveText", "You will only move 1 step next round.", "ستتحرك خطوة واحدة فقط في الدور القادم." },
                    { 54L, "DecreaseTimeText", "You will have less time to answer next question.", "لديك وقت أقل للسؤال القادم." },
                    { 55L, "StageReadyToMoveText", "Get ready to move", "استعد للتحرك" },
                    { 56L, "StagePlayersMovingText", "Moving", "جاري التحرك" },
                    { 57L, "StagePlayersTrapText", "Watch out for land mines", "احترس من الألغام" },
                    { 58L, "StagePlayersCutSceneText", "A monster appears!", "ظهر وحش!" },
                    { 59L, "StagePlayersBrawlText", "Brawl!", "معركة!" },
                    { 60L, "StagePlayersQuestioningText", "Answer the question!", "أجب على السؤال!" },
                    { 61L, "StageWaitRollDiceText", "Waiting for the other players to roll", "في انتظار باقي اللاعبين لرمي النرد" },
                    { 62L, "StageWaitOthersText", "Waiting for the other players", "في انتظار باقي اللاعبين" },
                    { 63L, "StageWaitPlayersQuestioningText", "Waiting for the other players to answer", "في انتظار إجابة باقي اللاعبين" },
                    { 64L, "MissionCompletedText", "Mission completed: {title}", "اكتملت المهمة: {title}" },
                    { 65L, "PowerUpOnYouText", "{actor} used {powerup} on you.", "{actor} استخدم {powerup} عليك." },
                    { 66L, "PowerUpOnOtherText", "{actor} used {powerup} on {target}.", "{actor} استخدم {powerup} على {target}." },
                    { 67L, "FinishLineText", "{name} reached the finish line.", "{name} وصل إلى خط النهاية." },
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CrystalMessages");
        }
    }
}
