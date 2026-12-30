using System;
using System.Collections.Generic;
using System.Linq;

namespace CityChallenges.Core
{
    /// <summary>One fact of the chronicle. Month -1: a fact without a date (the group "Before the chronicle").</summary>
    public sealed class ChronicleEntry
    {
        public int Month { get; set; }
        public string Kind { get; set; }
        public string Text { get; set; }
        public bool FromHistory { get; set; }
    }

    /// <summary>
    /// The mayor's chronicle (1.7): the facts of the city, newest first. Medals (also the old ones, from the history),
    /// levels, path choices, monuments and landmarks started, and the comebacks. Undated facts come last.
    /// At most 300 facts. No game types.
    /// </summary>
    public static class ChronicleRules
    {
        public const int MaxLines = 300;

        public static IList<ChronicleEntry> Build(RewardsState rewards, CityState medals, WonderCatalog wonders,
            LevelTable levels, TextTable texts, int now)
        {
            var facts = new List<ChronicleEntry>();
            if (rewards == null || medals == null || texts == null) return facts;

            foreach (MedalRecord record in medals.Medals.Values)
            {
                string name = texts.Get(TextKeys.ChallengeName(record.ChallengeId));
                if (record.Steps.Count > 0)
                {
                    foreach (KeyValuePair<MedalLevel, MedalStep> step in record.Steps)
                    {
                        facts.Add(MedalFact(name, step.Key, step.Value.Month, step.Value.FromHistory, texts));
                    }
                }
                else if (record.Level != MedalLevel.None)
                {
                    facts.Add(MedalFact(name, record.Level, record.Month, record.FromHistory, texts));
                }
            }

            if (levels != null)
            {
                foreach (KeyValuePair<int, int> pair in rewards.LevelMonths)
                {
                    if (pair.Key < 1 || pair.Key > levels.Top.Number || pair.Value < 0) continue;
                    string title = texts.Get(TextKeys.LevelTitle(levels.Get(pair.Key).Id));
                    facts.Add(new ChronicleEntry { Month = pair.Value, Kind = "level", Text = texts.Get(TextKeys.ChronicleLevel, pair.Key, title) });
                }

                // 1.7: a city from before the mod has its highest level without a month: one line, undated.
                int top = rewards.HighestLevel;
                if (top >= 1 && top <= levels.Top.Number && !rewards.LevelMonths.ContainsKey(top))
                {
                    string title = texts.Get(TextKeys.LevelTitle(levels.Get(top).Id));
                    facts.Add(new ChronicleEntry { Month = -1, Kind = "level", Text = texts.Get(TextKeys.ChronicleLevel, top, title) });
                }
            }

            if (rewards.PathMonths.Count > 0)
            {
                foreach (PathChoice choice in rewards.PathMonths)
                {
                    facts.Add(PathFact(choice.Path, choice.Month, texts));
                }
            }
            else if (rewards.Path != null && rewards.PathMonth >= 0)
            {
                facts.Add(PathFact(rewards.Path, rewards.PathMonth, texts));
            }

            foreach (WonderRecord record in rewards.Wonders)
            {
                string name = texts.Get(TextKeys.WonderName(record.Id));
                WonderDefinition def = wonders == null ? null : wonders.Find(record.Id);
                if (record.StartMonth < 0)
                {
                    // Complete before the mod saw it: no date.
                    facts.Add(new ChronicleEntry { Month = -1, Kind = "wonder", Text = texts.Get(TextKeys.ChronicleDone, name) });
                }
                else if (def != null && def.BuildMonths == 0)
                {
                    // Built at once: only the completion, in the month of the start.
                    facts.Add(new ChronicleEntry { Month = record.StartMonth, Kind = "wonder", Text = texts.Get(TextKeys.ChronicleDone, name) });
                }
                else
                {
                    facts.Add(new ChronicleEntry { Month = record.StartMonth, Kind = "wonder", Text = texts.Get(TextKeys.ChronicleStarted, name) });
                    // The completion is shown when it is not after the current month (the same rule as the news).
                    if (def != null && def.BuildMonths > 0 && record.StartMonth + def.BuildMonths <= now)
                    {
                        facts.Add(new ChronicleEntry { Month = record.StartMonth + def.BuildMonths, Kind = "wonder", Text = texts.Get(TextKeys.ChronicleDone, name) });
                    }
                }
            }

            foreach (KeyValuePair<string, ComebackState> pair in medals.Comebacks)
            {
                string name = texts.Get(TextKeys.ChallengeName(pair.Key));
                foreach (ComebackDone run in pair.Value.Done)
                {
                    facts.Add(new ChronicleEntry { Month = run.From, Kind = "crisis", Text = texts.Get(TextKeys.ChronicleCrisis, name) });
                    facts.Add(new ChronicleEntry
                    {
                        Month = run.MedalMonth >= 0 ? run.MedalMonth : -1,
                        Kind = "comeback",
                        Text = texts.Get(TextKeys.ChronicleComeback, name, run.To - run.From)
                    });
                }
                if (pair.Value.Since >= 0 && pair.Value.Since <= now)
                {
                    facts.Add(new ChronicleEntry { Month = pair.Value.Since, Kind = "crisis", Text = texts.Get(TextKeys.ChronicleCrisis, name) });
                }
            }

            // Stable: facts of one month keep the order they were added in. Undated facts (-1) come last.
            return facts.OrderByDescending(f => f.Month).Take(MaxLines).ToList();
        }

        private static ChronicleEntry MedalFact(string name, MedalLevel level, int month, bool fromHistory, TextTable texts)
        {
            return new ChronicleEntry
            {
                Month = month,
                Kind = "medal",
                Text = texts.Get(TextKeys.ChronicleMedal, name, texts.Get(MedalKey(level))),
                FromHistory = fromHistory
            };
        }

        private static ChronicleEntry PathFact(string path, int month, TextTable texts)
        {
            return new ChronicleEntry { Month = month, Kind = "path", Text = texts.Get(TextKeys.ChroniclePath, texts.Get(TextKeys.PathName(path))) };
        }

        private static string MedalKey(MedalLevel level)
        {
            if (level == MedalLevel.Gold) return TextKeys.MedalGold;
            if (level == MedalLevel.Silver) return TextKeys.MedalSilver;
            return TextKeys.MedalBronze;
        }
    }
}
