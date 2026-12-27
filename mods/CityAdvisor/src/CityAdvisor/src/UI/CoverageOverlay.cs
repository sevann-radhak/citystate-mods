using System.Collections.Generic;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using UnityEngine;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// Map drawings of the coverage features, each on its own canvas: the service area of the selected
    /// building, the lots of a plan, the 400 m rings and the preview ring of a plan.
    /// Every method is safe before Create.
    /// </summary>
    public sealed class CoverageOverlay
    {
        /// <summary>Lots drawn for one service area. The detail box says how many are not drawn.</summary>
        public const int MaxCatchmentLines = 400;

        /// <summary>Lots drawn for one plan.</summary>
        public const int MaxGapMarkers = 2000;

        private const float Lift = 2f;
        private const float LineWidth = 1.5f;
        private const float MarkerSize = 6f;
        private const float GapMarkerSize = 8f;

        private SGModDraw catchment, gap;
        private readonly RingRenderer rings = new();

        /// <summary>True when the rings have a mesh to draw.</summary>
        public int RingCount => rings.Count;

        /// <summary>Strength of the rings (fill opacity), 0.02 .. 0.30.</summary>
        public void SetRingStrength(float strength)
        {
            rings.SetOpacity(strength);
        }

        public float EdgeOpacity => rings.EdgeOpacity;

        /// <summary>2.2.1: the ground changed (a new city, or earth moved by a tool): the rings read the heights again on the next build.</summary>
        public void GroundChanged()
        {
            rings.GroundChanged();
        }

        public void Create()
        {
            Destroy();
            catchment = new SGModDraw();
            gap = new SGModDraw();
            rings.Create();
        }

        public void Destroy()
        {
            catchment?.Dispose();
            catchment = null;
            gap?.Dispose();
            gap = null;
            rings.Destroy();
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
            Color category = Palette.ForBuilding(building.Category, building.Snapshot.Kind);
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

        /// <summary>A marker on each lot of a plan: red without service, gold when its building is full.</summary>
        public void ShowGap(AdvicePlan plan)
        {
            ClearGap();
            if (gap == null || plan == null)
            {
                return;
            }

            Color colour = plan.ForUnserved ? Palette.MapRed : Palette.MapGold;
            int drawn = Mathf.Min(plan.Lots.Count, MaxGapMarkers);
            for (int i = 0; i < drawn; i++)
            {
                LotNeedSnapshot lot = plan.Lots[i];
                gap.Marker(new Vector3(lot.X, lot.Y + Lift, lot.Z), colour, GapMarkerSize);
            }
        }

        public void ClearGap()
        {
            gap?.Clear();
        }

        /// <summary>
        /// The 400 m rings of the shown buildings: one soft disc each, in the colour of the building's level or
        /// category. Overlapping discs add up, so the places with most coverage are darkest. A closed building has a grey,
        /// almost empty ring: where it would serve once switched on.
        /// </summary>
        public void ShowRings(IEnumerable<BuildingReport> buildings)
        {
            var list = new List<(Vector3 Centre, Color Colour, bool Faint)>();
            if (buildings != null)
            {
                foreach (BuildingReport building in buildings)
                {
                    Vector3 centre = new(building.Snapshot.X, building.Snapshot.Y, building.Snapshot.Z);
                    bool grey = RingRules.IsGrey(building);
                    list.Add((centre, grey ? Palette.ClosedRing : Palette.ForBuilding(building.Category, building.Snapshot.Kind), grey));
                }
            }
            rings.Build(list);
        }

        public void ClearRings()
        {
            rings.ClearMeshes();
        }

        /// <summary>The preview ring of a planned site (1.5 times the fill strength).</summary>
        public void ShowPlanPreview(bool show, Vector3 site)
        {
            rings.SetPreview(show, site, Palette.MapGold);
        }

        /// <summary>Draws the rings for this frame. Called from the runner's LateUpdate.</summary>
        public void DrawRings(Camera cam)
        {
            rings.Draw(cam);
        }

        /// <summary>The "Rings drawn" line, once after the first frame with rings. Null otherwise.</summary>
        public string TakeDrawLog()
        {
            return rings.TakeDrawLog();
        }
    }
}
