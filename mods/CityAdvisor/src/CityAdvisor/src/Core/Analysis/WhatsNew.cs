using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Localization;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>What a card of the "What's new" window does with its button. The host knows how to do each one.</summary>
    public enum WhatsNewAction
    {
        /// <summary>No button.</summary>
        None,

        /// <summary>Opens the panel on the Transport category (the bus advice).</summary>
        ShowBusAdvice,

        /// <summary>Switches to the dark theme; pressed again in the dark theme, switches back to light (the label says which).</summary>
        TryDarkTheme,

        /// <summary>2.5.0: opens the newest edition of the yearly paper.</summary>
        ShowNewspaper,
    }

    /// <summary>The sample gauges a card shows: its subject, not its place in the window.</summary>
    public enum WhatsNewTheme
    {
        None,
        Education,
        Safety,
        Transport,
    }

    /// <summary>One card of the "What's new" window: the version that brought it, its two text keys and its button.</summary>
    public sealed record WhatsNewCard(string Version, string TitleKey, string BodyKey, WhatsNewAction Action)
    {
        /// <summary>1.7.1: a small change: it comes after the main cards of the other versions, so it never takes the place of one of them.</summary>
        public bool Minor { get; init; }

        /// <summary>2.3.0: a small card shows only next to at most this many main cards, so the window stays within 15 s.</summary>
        public int MaxMainCards { get; init; } = WhatsNew.MaxCards;

        /// <summary>The sample gauges in the picture of the card (Novedades window). None: the picture turns by step.</summary>
        public WhatsNewTheme Theme { get; init; } = WhatsNewTheme.None;

        /// <summary>2.5.1: the picture of the card, a file name in the mod's Images folder. Null, or a missing file: the sample gauges.</summary>
        public string Picture { get; init; }

        /// <summary>The label key of the button, or null when the card has none.</summary>
        public string ButtonKey => Action switch
        {
            WhatsNewAction.ShowBusAdvice => TextKeys.WhatsNewShow,
            WhatsNewAction.ShowNewspaper => TextKeys.WhatsNewShow,
            WhatsNewAction.TryDarkTheme => TextKeys.WhatsNewTry,
            _ => null,
        };

        /// <summary>
        /// The label key of the button in the theme shown now. The theme button toggles: "Try" in the light theme,
        /// "Light" in the dark theme, so the player can go back from the same card.
        /// </summary>
        public string ButtonKeyFor(bool darkTheme)
        {
            return Action == WhatsNewAction.TryDarkTheme && darkTheme ? TextKeys.ConfigThemeLight : ButtonKey;
        }
    }

    /// <summary>What the host opens when a city is ready.</summary>
    public enum StartupWindow
    {
        None,
        Tour,
        News,
    }

    /// <summary>
    /// The "What's new" window and the NEW chips (design 1.2.1, section 6). Pure data and rules, no Unity: a table of cards
    /// by version, which ones to show for the last version the player saw, and which NEW chips are still on.
    /// To add a version: add its cards to <see cref="Table"/>, its chip ids to <see cref="ChipIds"/>, and raise <see cref="CurrentVersion"/>.
    /// </summary>
    public static class WhatsNew
    {
        /// <summary>The mod's version. A test keeps it equal to the one in mod.json.</summary>
        public const string CurrentVersion = "2.7.1";   // 1.7.2 and 2.7.1 have no card: their fixes are in the Steam note

        /// <summary>
        /// The window shows at most this many cards, the newest first. Release rule: 15 seconds to read for any gap (see TutorialTime).
        /// 1.3.1 has three cards: the two of 1.3.1 and the main card of 1.3.0, so a player from 1.2.x reads the news of both.
        /// </summary>
        public const int MaxCards = 3;

        /// <summary>
        /// The version of a player who has the tour done but no <c>lastSeenVersion</c> in settings.json. That field is new in 1.2.1,
        /// and <c>welcomeDone</c> exists since the first Workshop release (1.0.0, commit 872aa24). So such a player comes from 1.0.0, 1.1.0 or
        /// 1.2.0 and the file cannot tell which. The window lists the news of every version after 1.0.0: it is shown only once, and a
        /// player from 1.2.0 who reads two cards he knows loses nothing, while one from 1.0.0 who got only the 1.2.1 cards would miss two releases.
        /// </summary>
        public const string BaselineVersion = "1.0.0";

        /// <summary>The window comes back in the same session after a game tool closed it, at most this many times.</summary>
        public const int MaxInterrupts = 2;

        /// <summary>A NEW chip goes away after this many city loads (or at the first click, whichever comes first).</summary>
        public const int ChipCityLoads = 3;

        /// <summary>Chip id of the bus advice cards.</summary>
        public const string ChipBusAdvice = "bus-advice";

        /// <summary>Chip id of the theme row in the options window.</summary>
        public const string ChipTheme = "theme";

        /// <summary>Every NEW chip of the current version. 1.3.1 has none: the chips of 1.2.1 are old news.</summary>
        public static readonly IReadOnlyList<string> ChipIds = Array.Empty<string>();

        /// <summary>A NEW chip shows only when it belongs to the current version (<see cref="ChipIds"/>) and is still visible.</summary>
        public static bool ChipShown(string id, IReadOnlyCollection<string> retired, int cityLoads)
        {
            return id != null && ChipIds.Contains(id) && ChipVisible(id, retired, cityLoads);
        }

        /// <summary>The cards of every version, in the order they are shown inside one version.</summary>
        public static readonly IReadOnlyList<WhatsNewCard> Table = new[]
        {
            new WhatsNewCard("2.7.0", TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV270AchievementsBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Education, Picture = "new270.jpg" },
            new WhatsNewCard("2.6.0", TextKeys.WhatsNewV260ZonesTitle, TextKeys.WhatsNewV260ZonesBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Transport, Picture = "new260.jpg" },
            new WhatsNewCard("2.5.1", TextKeys.WhatsNewV251TransitTitle, TextKeys.WhatsNewV251TransitBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Transport, Picture = "new251.jpg" },
            new WhatsNewCard("2.5.0", TextKeys.WhatsNewV250PaperTitle, TextKeys.WhatsNewV250PaperBody, WhatsNewAction.ShowNewspaper),
            new WhatsNewCard("2.3.0", TextKeys.WhatsNewV230GuideTitle, TextKeys.WhatsNewV230GuideBody, WhatsNewAction.ShowBusAdvice) { Theme = WhatsNewTheme.Transport },
            new WhatsNewCard("2.2.1", TextKeys.WhatsNewV221MouseTitle, TextKeys.WhatsNewV221MouseBody, WhatsNewAction.None) { Minor = true, MaxMainCards = 1 },
            new WhatsNewCard("2.2.0",TextKeys.WhatsNewV220StoryTitle, TextKeys.WhatsNewV220StoryBody, WhatsNewAction.None),
            new WhatsNewCard("2.1.0", TextKeys.WhatsNewV210BusTitle, TextKeys.WhatsNewV210BusBody, WhatsNewAction.ShowBusAdvice) { Theme = WhatsNewTheme.Transport },
            new WhatsNewCard("2.1.0", TextKeys.WhatsNewV210ChartsTitle, TextKeys.WhatsNewV210ChartsBody, WhatsNewAction.None),
            new WhatsNewCard("2.1.0", TextKeys.WhatsNewV210PrivateTitle, TextKeys.WhatsNewV210PrivateBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Education },
            new WhatsNewCard("2.0.0", TextKeys.WhatsNewV200LookTitle, TextKeys.WhatsNewV200LookBody, WhatsNewAction.TryDarkTheme),
            new WhatsNewCard("2.0.0", TextKeys.WhatsNewV200IconsTitle, TextKeys.WhatsNewV200IconsBody, WhatsNewAction.None),
            new WhatsNewCard("2.0.0", TextKeys.PanelDoFirst, TextKeys.WhatsNewV200FirstBody, WhatsNewAction.None),
            new WhatsNewCard("1.9.0", TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV190FoldBody, WhatsNewAction.None),
            new WhatsNewCard("1.9.0", TextKeys.WhatsNewV190ToolbarTitle, TextKeys.WhatsNewV190ToolbarBody, WhatsNewAction.None) { Minor = true },
            new WhatsNewCard("1.9.0", TextKeys.WhatsNewV190F1Title, TextKeys.WhatsNewV190F1Body, WhatsNewAction.None) { Minor = true },
            new WhatsNewCard("1.8.1", TextKeys.WhatsNewV181KeysTitle, TextKeys.WhatsNewV181KeysBody, WhatsNewAction.None) { Minor = true },
            new WhatsNewCard("1.8.0", TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV180TrucksBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Safety },
            new WhatsNewCard("1.7.1", TextKeys.WhatsNewV171FireTitle, TextKeys.WhatsNewV171FireBody, WhatsNewAction.None) { Minor = true, Theme = WhatsNewTheme.Safety },
            new WhatsNewCard("1.7.0", TextKeys.WhatsNewV170BusinessTitle, TextKeys.WhatsNewV170BusinessBody, WhatsNewAction.None),
            new WhatsNewCard("1.7.0", TextKeys.WhatsNewV170BusTitle, TextKeys.WhatsNewV170BusBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Transport },
            new WhatsNewCard("1.6.0", TextKeys.WhatsNewV160ResultTitle, TextKeys.WhatsNewV160ResultBody, WhatsNewAction.None),
            new WhatsNewCard("1.6.0", TextKeys.WhatsNewV160LotTitle, TextKeys.WhatsNewV160LotBody, WhatsNewAction.None),
            new WhatsNewCard("1.5.0", TextKeys.WhatsNewV150BusTitle, TextKeys.WhatsNewV150BusBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Transport },
            new WhatsNewCard("1.5.0", TextKeys.WhatsNewV150ClassTitle, TextKeys.WhatsNewV150ClassBody, WhatsNewAction.None),
            new WhatsNewCard("1.4.2", TextKeys.WhatsNewV142RidersTitle, TextKeys.WhatsNewV142RidersBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Transport },
            new WhatsNewCard("1.4.2", TextKeys.WhatsNewV142CountsTitle, TextKeys.WhatsNewV142CountsBody, WhatsNewAction.None),
            new WhatsNewCard("1.4.1", TextKeys.WhatsNewV141BusTitle, TextKeys.WhatsNewV141BusBody, WhatsNewAction.None) { Theme = WhatsNewTheme.Transport },
            new WhatsNewCard("1.4.0", TextKeys.WhatsNewV140PlansTitle, TextKeys.WhatsNewV140PlansBody, WhatsNewAction.None),
            new WhatsNewCard("1.4.0", TextKeys.WhatsNewV140IconTitle, TextKeys.WhatsNewV140IconBody, WhatsNewAction.None),
            new WhatsNewCard("1.3.2", TextKeys.WhatsNewV132ExpandTitle, TextKeys.WhatsNewV132ExpandBody, WhatsNewAction.None),
            new WhatsNewCard("1.3.1", TextKeys.WhatsNewV131HomeTitle, TextKeys.WhatsNewV131HomeBody, WhatsNewAction.None),
            new WhatsNewCard("1.3.1", TextKeys.WhatsNewV131RiskTitle, TextKeys.WhatsNewV131RiskBody, WhatsNewAction.None),
            new WhatsNewCard("1.3.0", TextKeys.WhatsNewV130ValueTitle, TextKeys.WhatsNewV130ValueBody, WhatsNewAction.None),
        };

        /// <summary>
        /// The cards to show to a player who last saw <paramref name="lastSeenVersion"/>: those of versions after it, up to
        /// <paramref name="currentVersion"/>, the newest version first (and the table order inside a version), the minor cards last, at most <see cref="MaxCards"/>.
        /// A missing or unreadable last version counts as 0.0 (a player who updated from a version before this window existed).
        /// </summary>
        public static IReadOnlyList<WhatsNewCard> CardsFor(string lastSeenVersion, string currentVersion = CurrentVersion)
        {
            return CardsFor(Table, lastSeenVersion, currentVersion);
        }

        /// <summary>The same rule over any table (the tests use their own).</summary>
        public static IReadOnlyList<WhatsNewCard> CardsFor(IEnumerable<WhatsNewCard> table, string lastSeenVersion, string currentVersion)
        {
            Version last = Parse(lastSeenVersion) ?? new Version(0, 0);
            Version current = Parse(currentVersion) ?? new Version(0, 0);
            List<WhatsNewCard> picked = table
                .Select((card, index) => (card, index, version: Parse(card.Version) ?? new Version(0, 0)))
                .Where(x => x.version > last && x.version <= current)
                .OrderBy(x => x.card.Minor)
                .ThenByDescending(x => x.version)
                .ThenBy(x => x.index)
                .Take(MaxCards)
                .Select(x => x.card)
                .ToList();
            // 2.3.0: a small card that allows fewer main cards than this jump has is left out (the window stays within 15 s).
            int main = picked.Count(c => !c.Minor);
            return picked.Where(c => !c.Minor || c.MaxMainCards >= main).ToList();
        }

        /// <summary>
        /// What opens when a city is ready. A new player (tour not done) gets the tour, and never the news. A player who
        /// finished the tour gets the news once after each update that has cards for them. Nothing otherwise.
        /// </summary>
        public static StartupWindow Startup(bool welcomeDone, string lastSeenVersion, string currentVersion = CurrentVersion)
        {
            if (!welcomeDone)
            {
                return StartupWindow.Tour;
            }

            return CardsFor(EffectiveLastSeen(welcomeDone, lastSeenVersion), currentVersion).Count > 0 ? StartupWindow.News : StartupWindow.None;
        }

        /// <summary>
        /// The version to count the news from. The saved one; or, when there is none, <see cref="BaselineVersion"/> for a player who did the
        /// tour (see there) and nothing (null: the tour comes first) for a new player.
        /// </summary>
        public static string EffectiveLastSeen(bool welcomeDone, string lastSeenVersion)
        {
            if (Parse(lastSeenVersion) != null)
            {
                return lastSeenVersion.Trim();
            }

            return welcomeDone ? BaselineVersion : null;
        }

        /// <summary>
        /// The settings after the tour is finished (Start playing, Skip or the X). A new player (tour not done before) also gets the
        /// current version as seen, so the news window never follows the tour. A player who watched the tour again keeps his version.
        /// </summary>
        public static (bool WelcomeDone, string LastSeenVersion) AfterTour(bool welcomeDone, string lastSeenVersion, string currentVersion = CurrentVersion)
        {
            return (true, welcomeDone ? lastSeenVersion : currentVersion);
        }

        /// <summary>True when a NEW chip is shown: it was not clicked (retired) and fewer than <see cref="ChipCityLoads"/> cities were loaded since the update.</summary>
        public static bool ChipVisible(string id, IReadOnlyCollection<string> retired, int cityLoads)
        {
            return id != null && cityLoads < ChipCityLoads && (retired == null || !retired.Contains(id));
        }

        private static Version Parse(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && Version.TryParse(text.Trim(), out Version v) ? v : null;
        }
    }
}
