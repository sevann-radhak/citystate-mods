using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>Size of an explosion at a fire.</summary>
    public enum ExplosionSize { Small = 0, Medium = 1, Large = 2 }

    /// <summary>One explosion of a fire. Time is in game seconds since the fire started.</summary>
    public readonly struct Explosion
    {
        public Explosion(ExplosionSize size, double time, bool onRoof, double heightShare, int side)
        {
            Size = size;
            Time = time;
            OnRoof = onRoof;
            HeightShare = heightShare;
            Side = side;
        }

        /// <summary>Size of the explosion.</summary>
        public ExplosionSize Size { get; }

        /// <summary>Time in game seconds since the fire started.</summary>
        public double Time { get; }

        /// <summary>True for an explosion on the roof.</summary>
        public bool OnRoof { get; }

        /// <summary>Height on the building: 0 at the ground, 1 at the top.</summary>
        public double HeightShare { get; }

        /// <summary>Side group: 0 or 1.</summary>
        public int Side { get; }
    }

    /// <summary>
    /// The explosions of one fire, planned from its seed: which, where and when. Only facts and times are planned here; the game
    /// shows them. Nothing here knows the game.
    /// </summary>
    public static class ExplosionPlan
    {
        /// <summary>Quiet time after a small explosion, in real seconds (see <see cref="ExplosionGate"/>).</summary>
        public const double SmallGapSeconds = 8.0;

        /// <summary>Quiet time after a medium or large explosion, in real seconds.</summary>
        public const double MediumGapSeconds = 13.0;

        /// <summary>Gap after an explosion is three times larger when the later one is large (the game may run at speed 3).</summary>
        public const double LargeLaterFactor = 3.0;

        // The large explosion needs this much free burning time (game seconds).
        private const double LargeMinFreeSeconds = 20.0;

        /// <summary>
        /// Time the fire burns freely, in game seconds: the smaller of the limit and the crew arrival. NaN or +infinity for the arrival
        /// means no crew comes. A bad limit (NaN, infinite or negative) or a negative arrival gives 0.
        /// </summary>
        /// <param name="limit">Time limit of the fire in seconds.</param>
        /// <param name="crewArrival">Crew arrival in seconds, or NaN when no crew comes.</param>
        public static double FreeSeconds(double limit, double crewArrival)
        {
            if (double.IsNaN(limit) || double.IsInfinity(limit) || limit < 0.0) return 0.0;
            if (double.IsNaN(crewArrival) || double.IsPositiveInfinity(crewArrival)) return limit;
            if (crewArrival < 0.0) return 0.0;
            return Math.Min(limit, crewArrival);
        }

        /// <summary>
        /// The explosions of a fire, sorted by time. Always draws the 21 values of the explosion stream, in the order of the spec. A
        /// small fire, or a fire with no free burning time, has none.
        /// </summary>
        /// <param name="facts">Facts of the building and the fire.</param>
        /// <param name="character">Character of the fire from <see cref="FireScene"/>.</param>
        /// <param name="crewArrival">Crew arrival in seconds, or NaN when no crew comes.</param>
        /// <param name="drill">True for a drill: a heavy-industry fire always has its large explosion.</param>
        public static IReadOnlyList<Explosion> Of(SceneFacts facts, FireCharacter character, double crewArrival, bool drill)
        {
            var dice = new SceneDice(facts.Seed, SceneSeed.ExplosionStream);
            double largeValue = dice.Next();
            double largeTime = dice.Next();
            double mediumValue = dice.Next();
            double mediumTime1 = dice.Next();
            double mediumTime2 = dice.Next();
            double smallValue = dice.Next();
            double smallTime1 = dice.Next();
            double smallTime2 = dice.Next();
            double smallTime3 = dice.Next();
            double largeHeight = dice.Next(), largeSide = dice.Next();
            double medium1Height = dice.Next(), medium1Side = dice.Next();
            double medium2Height = dice.Next(), medium2Side = dice.Next();
            double small1Height = dice.Next(), small1Side = dice.Next();
            double small2Height = dice.Next(), small2Side = dice.Next();
            double small3Height = dice.Next(), small3Side = dice.Next();

            var plan = new List<Explosion>();
            double free = FreeSeconds(facts.Limit, crewArrival);
            if (facts.Level == FireLevel.Small || free <= 0.0) return plan;

            int floors = facts.Floors;
            int largeCount = 0;
            int mediumCount = 0;
            int smallCount = 0;
            if (facts.HeavyIndustry && free >= LargeMinFreeSeconds)
            {
                if (drill || facts.Level == FireLevel.Extreme) largeCount = 1;
                else if (facts.Level == FireLevel.Large && largeValue < 0.5) largeCount = 1;
            }
            if ((facts.Kind == BuildingKind.Factory && (facts.Level == FireLevel.Large || facts.Level == FireLevel.Extreme))
                || (facts.HeavyIndustry && facts.Level == FireLevel.Moderate))
            {
                mediumCount = (int)(mediumValue * 3);
            }
            if (character != FireCharacter.Smoulder)
            {
                smallCount = facts.Kind == BuildingKind.Factory ? 1 + (int)(smallValue * 3) : (int)(smallValue * 2);
            }

            // Candidates in the order they are accepted: large, medium 1 and 2, small 1 to 3.
            var candidates = new List<(ExplosionSize Size, double Time, double Height, double Side)>(6);
            if (largeCount >= 1) candidates.Add((ExplosionSize.Large, (0.60 + 0.25 * largeTime) * free, largeHeight, largeSide));
            if (mediumCount >= 1) candidates.Add((ExplosionSize.Medium, (0.40 + 0.50 * mediumTime1) * free, medium1Height, medium1Side));
            if (mediumCount >= 2) candidates.Add((ExplosionSize.Medium, (0.40 + 0.50 * mediumTime2) * free, medium2Height, medium2Side));
            if (smallCount >= 1) candidates.Add((ExplosionSize.Small, (0.25 + 0.65 * smallTime1) * free, small1Height, small1Side));
            if (smallCount >= 2) candidates.Add((ExplosionSize.Small, (0.25 + 0.65 * smallTime2) * free, small2Height, small2Side));
            if (smallCount >= 3) candidates.Add((ExplosionSize.Small, (0.25 + 0.65 * smallTime3) * free, small3Height, small3Side));

            var accepted = new List<(ExplosionSize Size, double Time)>(candidates.Count);
            foreach (var candidate in candidates)
            {
                bool conflict = false;
                foreach (var other in accepted)
                {
                    if (Conflicts(candidate.Time, candidate.Size, other.Time, other.Size))
                    {
                        conflict = true;
                        break;
                    }
                }
                if (conflict) continue;
                accepted.Add((candidate.Size, candidate.Time));
                plan.Add(Place(candidate.Size, candidate.Time, candidate.Height, candidate.Side, floors));
            }

            plan.Sort((p, q) => p.Time.CompareTo(q.Time));
            return plan;
        }

        /// <summary>Index of the first explosion with a time after <paramref name="elapsed"/>, or the count when there is none.</summary>
        /// <param name="plan">The plan of the fire.</param>
        /// <param name="elapsed">Seconds since the fire started.</param>
        public static int FirstAfter(IReadOnlyList<Explosion> plan, double elapsed)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Time > elapsed) return i;
            }
            return plan.Count;
        }

        // Gap after an explosion of this size, in game seconds.
        private static double GapAfter(ExplosionSize size) => size == ExplosionSize.Small ? SmallGapSeconds : MediumGapSeconds;

        // Two explosions conflict when the later one is too near the earlier one. Equal times always conflict.
        private static bool Conflicts(double timeA, ExplosionSize sizeA, double timeB, ExplosionSize sizeB)
        {
            double early = timeA, late = timeB;
            ExplosionSize earlySize = sizeA, lateSize = sizeB;
            if (timeB < timeA)
            {
                early = timeB; late = timeA;
                earlySize = sizeB; lateSize = sizeA;
            }
            double gap = GapAfter(earlySize) * (lateSize == ExplosionSize.Large ? LargeLaterFactor : 1.0);
            return late - early < gap;
        }

        private static Explosion Place(ExplosionSize size, double time, double height, double side, int floors)
        {
            int sideGroup = (int)(side * 2);
            if (size == ExplosionSize.Small)
            {
                int floor = Clamp((int)(height * floors), floors);
                return new Explosion(size, time, false, FireScene.FloorShare(floor, floors), sideGroup);
            }
            if (size == ExplosionSize.Large || height < 0.5)
            {
                return new Explosion(size, time, true, 1.0, 0);
            }
            int medium = Clamp((int)(height * 2 * floors) - floors, floors);
            return new Explosion(size, time, false, FireScene.FloorShare(medium, floors), sideGroup);
        }

        private static int Clamp(int floor, int floors) => Math.Min(Math.Max(floor, 0), floors - 1);
    }

    /// <summary>
    /// The one gate for the whole city: it stops two explosions from going off close together. Times are real seconds, counted only
    /// while the game is not paused. Asking allocates nothing.
    /// </summary>
    public sealed class ExplosionGate
    {
        private double _quietUntil = double.NegativeInfinity;

        /// <summary>Answer for an explosion that is due.</summary>
        /// <param name="size">Size of the explosion.</param>
        /// <param name="now">Real seconds now, not counting pauses.</param>
        /// <param name="dueAt">Real seconds when the explosion is due.</param>
        /// <param name="crewThere">True when the crew is at the fire.</param>
        public GateAnswer Ask(ExplosionSize size, double now, double dueAt, bool crewThere)
        {
            if (size != ExplosionSize.Small && crewThere) return GateAnswer.Drop;
            if (now >= _quietUntil)
            {
                _quietUntil = now + (size == ExplosionSize.Small ? ExplosionPlan.SmallGapSeconds : ExplosionPlan.MediumGapSeconds);
                return GateAnswer.Start;
            }
            if (_quietUntil - dueAt > 4.0) return GateAnswer.Drop;
            return GateAnswer.Wait;
        }

        /// <summary>Forget the quiet time. Call when a city is loaded.</summary>
        public void Reset()
        {
            _quietUntil = double.NegativeInfinity;
        }
    }

    /// <summary>Answer of the gate for one explosion.</summary>
    public enum GateAnswer { Start, Wait, Drop }
}
