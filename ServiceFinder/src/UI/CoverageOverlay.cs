using ServiceFinder.src.Core.Analysis;

using ServiceFinder.src.Core.Coverage;

using System.Collections.Generic;

using UnityEngine;



namespace ServiceFinder.src.UI

{

    /// <summary>

    /// Map drawings of the coverage features, each on its own canvas: the service area of the selected

    /// building, the lots of a coverage card, and the 400 m rings. Every method is safe before Create.

    /// </summary>

    public sealed class CoverageOverlay

    {

        /// <summary>Lots drawn for one service area. The detail box says how many are not drawn.</summary>

        public const int MaxCatchmentLines = 400;



        /// <summary>Lots drawn for one coverage card.</summary>

        public const int MaxGapMarkers = 2000;



        private const float Lift = 2f;

        private const float LineWidth = 1.5f;

        private const float MarkerSize = 6f;

        private const float GapMarkerSize = 8f;

        private const float RingWidth = 2f;

        private const float RingAlpha = 0.45f;          // Soft outer border of the 400 m area
        private const float RingCentreAlpha = 0.22f;    // Strong next to the building ...
        private const float RingEdgeAlpha = 0.04f;      // ... and soft at the 400 m edge
        private const int RingBands = 8;



        private SGModDraw catchment, gap, rings;



        public void Create()

        {

            Destroy();

            catchment = new SGModDraw();

            gap = new SGModDraw();

            rings = new SGModDraw();

        }



        public void Destroy()

        {
            catchment?.Dispose();

            catchment = null;
            gap?.Dispose();

            gap = null;
            rings?.Dispose();

            rings = null;

        }



        /// <summary>Lines from the building to each lot it serves, and a marker on each lot. Far lots are gold.</summary>

        public void ShowCatchment(BuildingReport building, Catchment area)

        {

            ClearCatchment();

            if (catchment == null || building == null || area == null)

            {

                return;

            }



            Vector3 centre = new(building.Snapshot.X, building.Snapshot.Y + Lift, building.Snapshot.Z);

            Color category = Palette.ForCategory(building.Category);

            int drawn = Mathf.Min(area.Count, MaxCatchmentLines);

            for (int i = 0; i < drawn; i++)

            {

                ServedLot served = area.Lots[i];

                Vector3 lot = new(served.Lot.X, served.Lot.Y + Lift, served.Lot.Z);

                Color colour = served.Need.IsFar ? Palette.MapGold : category;

                catchment.Line(centre, lot, colour, LineWidth);

                catchment.Marker(lot, colour, MarkerSize);

            }

        }



        public void ClearCatchment()

        {

            catchment?.Clear();

        }



        /// <summary>A marker on each lot of a coverage card: red when uncovered, gold when far.</summary>

        public void ShowGap(ServiceCoverage coverage)

        {

            ClearGap();

            if (gap == null || coverage == null)

            {

                return;

            }



            Color colour = coverage.Gap == CoverageGap.Uncovered ? Palette.MapRed : Palette.MapGold;

            int drawn = Mathf.Min(coverage.Lots.Count, MaxGapMarkers);

            for (int i = 0; i < drawn; i++)

            {

                LotNeedSnapshot lot = coverage.Lots[i];

                gap.Marker(new Vector3(lot.X, lot.Y + Lift, lot.Z), colour, GapMarkerSize);

            }

        }



        public void ClearGap()

        {

            gap?.Clear();

        }



        /// <summary>
        /// Each building: a soft gradient from its own service colour (strong next to the building, faint at
        /// the 400 m edge), with a soft border. Where areas overlap the bands add up, so the colour gets darker:
        /// more coverage.
        /// </summary>
        public void ShowRings(IEnumerable<BuildingReport> buildings)
        {
            ClearRings();
            if (rings == null || buildings == null)
            {
                return;
            }

            float radius = CoverageThresholds.FreeDistanceMeters;
            float step = radius / RingBands;
            foreach (BuildingReport building in buildings)
            {
                Color colour = Palette.ForCategory(building.Category);
                Vector3 centre = new(building.Snapshot.X, building.Snapshot.Y + Lift, building.Snapshot.Z);

                // Each band is as wide as one step, so neighbouring bands join into one gradient.
                for (int band = 1; band <= RingBands; band++)
                {
                    float t = (float)band / RingBands;   // 1 at the edge
                    Color fill = colour;
                    fill.a = Mathf.Lerp(RingCentreAlpha, RingEdgeAlpha, t);
                    rings.Circle(centre, radius * t, fill, step * 1.15f);
                }

                Color border = colour;
                border.a = RingAlpha;
                rings.Circle(centre, radius, border, RingWidth);
            }
        }

        public void ClearRings()

        {

            rings?.Clear();

        }

    }

}

