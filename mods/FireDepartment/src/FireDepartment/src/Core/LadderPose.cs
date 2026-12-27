using System;

namespace FireDepartment.Core
{
    /// <summary>What the ladder of a ladder truck does now.</summary>
    public enum LadderPhase { Stowed, Raising, Up, Lowering }

    /// <summary>
    /// The pose of a ladder at one moment, in truck coordinates: x to the right, y up, z forward. The tip is measured from the pivot.
    /// </summary>
    public readonly struct LadderOutput
    {
        public LadderOutput(double turn, double raise, double length, double tipX, double tipY, double tipZ, bool spraying, bool fits)
        {
            Turn = turn;
            Raise = raise;
            Length = length;
            TipX = tipX;
            TipY = tipY;
            TipZ = tipZ;
            Spraying = spraying;
            Fits = fits;
        }

        /// <summary>Turn of the turntable in degrees, to the right is positive. 0 is straight ahead.</summary>
        public double Turn { get; }

        /// <summary>Angle of the ladder above the horizon in degrees, 0 to 75.</summary>
        public double Raise { get; }

        /// <summary>Length of the ladder in metres, from the stowed length to 30 m.</summary>
        public double Length { get; }

        /// <summary>Tip, x, in metres from the pivot.</summary>
        public double TipX { get; }

        /// <summary>Tip, height, in metres from the pivot.</summary>
        public double TipY { get; }

        /// <summary>Tip, z, in metres from the pivot.</summary>
        public double TipZ { get; }

        /// <summary>True when water comes from the tip: only in the state Up and when <see cref="Fits"/>.</summary>
        public bool Spraying { get; }

        /// <summary>
        /// True when the ladder can be raised to the wall: its tip, at every moment of the rise, is at most the wall distance from the pivot.
        /// False: the ladder stays stowed (zero turn and raise, stowed length) and never sprays.
        /// </summary>
        public bool Fits { get; }
    }

    /// <summary>
    /// The ladder of a ladder truck: stowed, raising, up, lowering. One position <c>p</c> runs from 0 (stowed) to 1 (up). Every pose is a
    /// function of <c>p</c> alone, so a ladder that turns back while it rises goes back along the same poses: no jump in angle, length or turn.
    /// Times are game seconds. Nothing here knows the game.
    /// </summary>
    public struct LadderPose
    {
        // Full rise takes this many seconds, full lowering this many.
        private const double RiseSeconds = 6.0;
        private const double LowerSeconds = 5.0;

        // The turn comes first: the first third of the way up is the turn, the rest is raise and extension. Down is the reverse.
        private const double TurnShare = 1.0 / 3.0;

        // Tip: 0.75 x building height, 3 m before the wall, never inside it. At the steepest angle the stowed length may come
        // this close to the wall (0.5 m) and no closer.
        private const double TipHeightShare = 0.75;
        private const double WallMargin = 3.0;
        private const double SteepestMarginMetres = 0.5;

        private const double MaxRaiseDegrees = 75.0;
        private const double MaxLength = 30.0;

        // Far away the ladder is always drawn stowed (metres from the camera).
        public const double FarMetres = 600.0;

        private double position;     // 0 stowed .. 1 up
        private double onSite;       // seconds on site, reset when the truck is not on site
        private LadderPhase phase;   // Stowed by default

        /// <summary>Where the ladder is now: 0 stowed, 1 up.</summary>
        public double Position => position;

        /// <summary>Phase of the ladder.</summary>
        public LadderPhase Phase => phase;

        /// <summary>Seconds the truck has been on site, counted while it is.</summary>
        public double SecondsOnSite => onSite;

        /// <summary>
        /// One step of game time. The ladder rises while the truck is on site and the fire is not out; otherwise it lowers.
        /// <paramref name="seconds"/>: game seconds of the step; bad values count as 0.
        /// </summary>
        public void Step(double seconds, bool onSiteNow, bool fireOut)
        {
            double step = Clean(seconds);
            bool up = onSiteNow && !fireOut;

            if (onSiteNow) onSite += step;
            else onSite = 0.0;

            // Phase changes keep the position: the ladder goes on from where it is.
            if (up && (phase == LadderPhase.Stowed || phase == LadderPhase.Lowering)) phase = LadderPhase.Raising;
            if (!up && (phase == LadderPhase.Raising || phase == LadderPhase.Up)) phase = LadderPhase.Lowering;

            if (phase == LadderPhase.Raising)
            {
                position += step / RiseSeconds;
                if (position >= 1.0)
                {
                    position = 1.0;
                    phase = LadderPhase.Up;
                }
            }
            else if (phase == LadderPhase.Lowering)
            {
                position -= step / LowerSeconds;
                if (position <= 0.0)
                {
                    position = 0.0;
                    phase = LadderPhase.Stowed;
                }
            }
        }

        /// <summary>
        /// The pose now. <paramref name="flatDistance"/>: metres on the ground from the pivot to the wall. <paramref name="dirX"/>,
        /// <paramref name="dirZ"/>: direction from the pivot to the wall in truck coordinates (need not be unit length; zero: straight ahead).
        /// <paramref name="buildingHeight"/>: metres of the building above the pivot. <paramref name="stowedLength"/>: metres of the ladder when stowed.
        /// The tip's flat distance from the pivot stays at or below the wall distance as the ladder rises, once it is past the wall (the
        /// stowed length can be longer than the wall distance at the start of the rise: that is the only time it is past the wall).
        /// If the stowed length would still reach past wall - 0.5 m at 75 degrees, it does not fit: stowed, never sprays.
        /// </summary>
        public LadderOutput Solve(double flatDistance, double dirX, double dirZ, double buildingHeight, double stowedLength)
        {
            double wall = Clean(flatDistance);
            double height = Clean(buildingHeight);
            double stowed = Math.Clamp(Clean(stowedLength), 0.0, MaxLength);

            double targetFlat = Math.Max(0.0, wall - WallMargin);
            double targetHeight = Math.Max(0.0, height * TipHeightShare);

            double heading = 0.0;
            double sideways = Clean(dirX), forward = Clean(dirZ);
            if (sideways != 0.0 || forward != 0.0) heading = Math.Atan2(sideways, forward) * 180.0 / Math.PI;

            bool fits = true;

            // Wanted angle for the tip height; then steeper, if needed, until the stowed length fits in front of the target.
            double raiseTop = targetHeight <= 0.0 ? 0.0 : Math.Min(MaxRaiseDegrees, Math.Atan2(targetHeight, targetFlat) * 180.0 / Math.PI);
            if (stowed > targetFlat)
            {
                raiseTop = Math.Max(raiseTop, Math.Acos(targetFlat / stowed) * 180.0 / Math.PI);
            }
            if (raiseTop > MaxRaiseDegrees)
            {
                raiseTop = MaxRaiseDegrees;
                if (stowed * Math.Cos(MaxRaiseDegrees * Math.PI / 180.0) > Math.Max(0.0, wall - SteepestMarginMetres)) fits = false;
            }
            if (!fits) return new LadderOutput(0.0, 0.0, stowed, 0.0, 0.0, stowed, false, false);

            double lengthMax = Math.Min(MaxLength, Math.Max(stowed, Math.Sqrt(targetFlat * targetFlat + targetHeight * targetHeight)));

            double turnShare = Math.Min(1.0, position / TurnShare);
            double raiseShare = Math.Clamp((position - TurnShare) / (1.0 - TurnShare), 0.0, 1.0);
            double lengthShare = raiseShare;

            // A wall nearer than the stowed ladder plus the margin: a turn while flat would sweep the tip through it. Raise first, then turn, then extend.
            if (stowed > wall - SteepestMarginMetres)
            {
                raiseShare = Math.Min(1.0, position / TurnShare);
                turnShare = Math.Clamp((position - TurnShare) / TurnShare, 0.0, 1.0);
                lengthShare = Math.Clamp((position - 2.0 * TurnShare) / (1.0 - 2.0 * TurnShare), 0.0, 1.0);
            }

            double turn = heading * turnShare;
            double raise = raiseTop * raiseShare;

            // The length grows with the raise, but never past the target: at most the stowed length or the length that reaches the target.
            double length = stowed + (lengthMax - stowed) * lengthShare;
            double cosRaise = Math.Cos(raise * Math.PI / 180.0);
            if (cosRaise > 1e-9) length = Math.Min(length, Math.Max(stowed, targetFlat / cosRaise));

            double raiseRad = raise * Math.PI / 180.0;
            double turnRad = turn * Math.PI / 180.0;
            double flat = length * Math.Cos(raiseRad);
            double tipX = flat * Math.Sin(turnRad);
            double tipY = length * Math.Sin(raiseRad);
            double tipZ = flat * Math.Cos(turnRad);

            return new LadderOutput(turn, raise, length, tipX, tipY, tipZ, phase == LadderPhase.Up, true);
        }

        /// <summary>True when the ladder is always drawn stowed: far away (above 600 m). Not a number: far.</summary>
        public static bool IsFar(double metres, double farMetres = FarMetres) => !(metres <= farMetres);

        private static double Clean(double value)
        {
            return double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : value;
        }
    }
}
