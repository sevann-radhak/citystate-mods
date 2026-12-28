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
                case NoticeKind.LevelUp:
                    return ModTexts.Get(TextKeys.NoticeLevelUp, notice.Count, LevelTitle(notice.Count));
                case NoticeKind.HistoryLevel:
                    return ModTexts.Get(TextKeys.NoticeHistoryLevel, notice.Count.ToString(CultureInfo.CurrentCulture),
                        notice.Number2, LevelTitle(notice.Number2));
                case NoticeKind.Yearly:
                    return ModTexts.Get(TextKeys.NoticeYearly, notice.Count);
                case NoticeKind.ChoosePath:
                    return ModTexts.Get(TextKeys.NoticeChoosePath);
                case NoticeKind.Festival:
                    return ModTexts.Get(TextKeys.NoticeFestival, notice.Count);
                case NoticeKind.WonderReady:
                    if (IsMonument(notice.WonderId)) return ModTexts.Get(TextKeys.NoticeMonumentReady, WonderName(notice.WonderId));
                    if (IsLandmark(notice.WonderId)) return ModTexts.Get(TextKeys.NoticeLandmarkReady, notice.Count, WonderName(notice.WonderId));
                    return ModTexts.Get(TextKeys.NoticeWonderReady, notice.Count, WonderName(notice.WonderId));
                case NoticeKind.WonderDone:
                    if (IsLandmark(notice.WonderId)) return ModTexts.Get(TextKeys.NoticeLandmarkDone, WonderName(notice.WonderId));
                    return ModTexts.Get(TextKeys.NoticeWonderDone, WonderName(notice.WonderId));
                case NoticeKind.LandmarkClosed:
                    return ModTexts.Get(TextKeys.NoticeLandmarkClosed, WonderName(notice.WonderId));
                case NoticeKind.WonderGone:
                    return ModTexts.Get(TextKeys.NoticeWonderGone, WonderName(notice.WonderId));
                default:
                    return string.Empty;
            }
        }

        /// <summary>True when the catalog lists the wonder as a landmark. False when it is not known.</summary>
        private static bool IsLandmark(string id)
        {
            WonderCatalog catalog = CityChallengesMod.Wonders;
            WonderDefinition def = catalog == null ? null : catalog.Find(id);
            return def != null && def.IsLandmark;
        }

        /// <summary>True when the catalog lists the wonder as a monument. False when it is not known.</summary>
        private static bool IsMonument(string id)
        {
            WonderCatalog catalog = CityChallengesMod.Wonders;
            WonderDefinition def = catalog == null ? null : catalog.Find(id);
            return def != null && def.IsMonument;
        }

        /// <summary>The name of a wonder, from the mod's texts.</summary>
        private static string WonderName(string id)
        {
            return ModTexts.Get(TextKeys.WonderName(id));
        }

        /// <summary>The title of a mayor level. Level notices exist only when the level table was read.</summary>
        private static string LevelTitle(int number)
        {
            return ModTexts.Get(TextKeys.LevelTitle(CityChallengesMod.Levels.Get(number).Id));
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
