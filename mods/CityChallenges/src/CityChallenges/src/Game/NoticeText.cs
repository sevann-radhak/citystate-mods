using System.Globalization;
using CityChallenges.Core;
using CityChallenges.Logic;

namespace CityChallenges.Game
{
    /// <summary>The text of each notice, from the mod's texts.</summary>
    internal static class NoticeText
    {
        internal static string Of(Notice notice)
        {
            switch (notice.Kind)
            {
                case NoticeKind.Medal:
                    return ModTexts.Get(TextKeys.NoticeMedal, ModTexts.Get(TextKeys.ChallengeName(notice.ChallengeId)), LevelName(notice.Level));
                case NoticeKind.MedalWithHelp:
                    return ModTexts.Get(TextKeys.NoticeMedalWithHelp, ModTexts.Get(TextKeys.ChallengeName(notice.ChallengeId)), LevelName(notice.Level));
                case NoticeKind.ChapterGold:
                    return ModTexts.Get(TextKeys.NoticeChapterGold, ModTexts.Get(TextKeys.ChapterName(notice.ChapterId)));
                case NoticeKind.History:
                    return ModTexts.Get(TextKeys.NoticeHistory, notice.Count.ToString(CultureInfo.CurrentCulture));
                case NoticeKind.Prize:
                    return ModTexts.Get(TextKeys.NoticePrize, notice.Amount.ToString("N0", CultureInfo.CurrentCulture));
                default:
                    return string.Empty;
            }
        }

        /// <summary>The name of a medal level: Bronze, Silver or Gold.</summary>
        internal static string LevelName(MedalLevel level)
        {
            switch (level)
            {
                case MedalLevel.Gold: return ModTexts.Get(TextKeys.MedalGold);
                case MedalLevel.Silver: return ModTexts.Get(TextKeys.MedalSilver);
                default: return ModTexts.Get(TextKeys.MedalBronze);
            }
        }
    }
}
