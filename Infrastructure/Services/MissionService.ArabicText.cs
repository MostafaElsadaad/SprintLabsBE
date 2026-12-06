using System.Globalization;

namespace Infrastructure.Services;

public partial class MissionService
{
    private static readonly IReadOnlyDictionary<string, string> ArabicGameMissionTitles =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["correct"] = "أجب إجابات صحيحة",
            ["correct_mcq"] = "أجب إجابات صحيحة عن أسئلة الاختيار من متعدد",
            ["correct_ordering"] = "أجب إجابات صحيحة عن أسئلة الترتيب",
            ["correct_matchingpairs"] = "أجب إجابات صحيحة عن أسئلة المطابقة",
            ["correct_fillblank"] = "أجب إجابات صحيحة عن أسئلة ملء الفراغ",
            ["correct_trueorfalse"] = "أجب إجابات صحيحة عن أسئلة الصح والخطأ",
            ["correct_draganddrop"] = "أجب إجابات صحيحة عن أسئلة السحب والإفلات",
            ["types"] = "أجب إجابات صحيحة عن أنواع مختلفة من الأسئلة",
            ["one_match"] = "أجب إجابات صحيحة في مباراة واحدة",
            ["answer_streak"] = "أجب إجابات صحيحة متتالية",
            ["quick"] = "أجب إجابات صحيحة بسرعة",
            ["matches"] = "أكمل المباريات",
            ["wins"] = "فز بالمباريات",
            ["ranked"] = "أكمل المباريات المصنفة",
            ["win_streak"] = "حقق انتصارات متتالية",
            ["podium"] = "أنه المباريات ضمن المراكز الثلاثة الأولى",
            ["monsters"] = "اهزم الوحوش",
            ["monster_cancel_move"] = "اهزم وحش إلغاء الحركة",
            ["monster_fog"] = "اهزم وحش الضباب",
            ["monster_move_back_two"] = "اهزم وحش التراجع خانتين",
            ["monster_move_back_four"] = "اهزم وحش التراجع أربع خانات",
            ["monster_skip_turn"] = "اهزم وحش تخطي الدور",
            ["monster_slow"] = "اهزم وحش الإبطاء",
            ["monster_types"] = "اهزم أنواعًا مختلفة من الوحوش",
            ["monster_streak"] = "حقق انتصارات متتالية على الوحوش",
            ["rolls"] = "ارمِ النرد",
            ["sixes"] = "احصل على الرقم ستة عند رمي النرد",
            ["repeat_dice"] = "كرر نتيجة رمي النرد على التوالي"
        };

    private static (string? Title, string? Description) GetArabicMissionText(string missionKey, int targetProgress)
    {
        var demoText = missionKey switch
        {
            "seed_use_shield" => ("مستكشف الدرع", "استخدم الدرع مرة واحدة."),
            "seed_answer_10" => ("التدريب طريق التقدم", "أجب عن عشرة أسئلة إجابة صحيحة."),
            "seed_win_3" => ("الفائز الثلاثي", "فز بثلاث مباريات."),
            "seed_repeat_dice" => ("رمية الحظ المزدوجة", "احصل على النتيجة نفسها في رميتين متتاليتين للنرد."),
            _ => ((string?)null, (string?)null)
        };
        if (demoText.Item1 is not null) return demoText;

        const string weeklyPrefix = "game_v1_weekly_";
        const string seasonalPrefix = "game_v1_seasonal_";
        var weekly = missionKey.StartsWith(weeklyPrefix, StringComparison.Ordinal);
        if (!weekly && !missionKey.StartsWith(seasonalPrefix, StringComparison.Ordinal)) return default;

        var key = missionKey[(weekly ? weeklyPrefix.Length : seasonalPrefix.Length)..];
        if (!ArabicGameMissionTitles.TryGetValue(key, out var title)) return default;

        var period = weekly ? "هذا الأسبوع" : "هذا الموسم";
        var target = targetProgress.ToString(CultureInfo.InvariantCulture);
        return (title, $"{title}. الهدف خلال {period}: {target}.");
    }
}
